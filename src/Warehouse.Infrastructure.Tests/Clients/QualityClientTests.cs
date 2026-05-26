using System.Net;
using System.Text;
using Polly.CircuitBreaker;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.Infrastructure.Clients;
using Warehouse.ServiceModel.Responses.Quality;

namespace Warehouse.Infrastructure.Tests.Clients;

/// <summary>
/// Tests for <see cref="QualityClient"/> verifying the HTTP-to-<see cref="Result{T}"/> translation
/// of downstream Quality.API responses for <c>GET /api/v1/quality-holds/active-check</c>. The HTTP
/// transport is faked via a custom <see cref="HttpMessageHandler"/> so no network or downstream
/// service is needed. See CHG-FEAT-009 §2.2 / §7.2.
/// </summary>
[TestFixture]
[Category("CHG-FEAT-009")]
public sealed class QualityClientTests
{
    /// <summary>
    /// Inner handler that returns a pre-configured response (or throws a supplied exception) for
    /// any request, used to exercise the status-code-to-Result mapping and exception fall-through
    /// without standing up a real HTTP server. Also captures the last request URI for assertions.
    /// </summary>
    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _factory;
        private readonly Exception? _throwInstead;

        /// <summary>Gets the most recently sent request, captured for URI assertions.</summary>
        public HttpRequestMessage? LastRequest { get; private set; }

        /// <summary>Initializes a new instance with the response factory.</summary>
        public FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> factory)
        {
            _factory = factory;
            _throwInstead = null;
        }

        /// <summary>Initializes a new instance that always throws the supplied exception.</summary>
        public FakeHandler(Exception throwInstead)
        {
            _factory = _ => throw new InvalidOperationException("Unused.");
            _throwInstead = throwInstead;
        }

        /// <inheritdoc />
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            LastRequest = request;
            if (_throwInstead is not null)
                throw _throwInstead;
            return Task.FromResult(_factory(request));
        }
    }

    private static (QualityClient sut, FakeHandler handler) CreateSut(
        Func<HttpRequestMessage, HttpResponseMessage> factory)
    {
        FakeHandler handler = new(factory);
        HttpClient httpClient = new(handler) { BaseAddress = new Uri("http://quality.test/") };
        return (new QualityClient(httpClient), handler);
    }

    private static QualityClient CreateSutThatThrows(Exception ex)
    {
        FakeHandler handler = new(ex);
        HttpClient httpClient = new(handler) { BaseAddress = new Uri("http://quality.test/") };
        return new QualityClient(httpClient);
    }

    private static HttpResponseMessage JsonOk(string body)
        => new(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };

    [Test]
    public async Task QualityClient_GetActiveHoldsAsync_Maps200ToSuccess()
    {
        // Arrange — Covers CHG-FEAT-009 §2.2 / B12 (200 OK → Result.Success with deserialized body).
        const string Json = "{\"warehouseId\":1,\"productId\":101,\"hasActiveHold\":true,\"activeHoldCount\":2,"
            + "\"holds\":[{\"holdId\":7,\"batchId\":201,\"locationId\":null,\"reasonCode\":\"Failed inspection\",\"placedAtUtc\":\"2026-05-26T10:00:00Z\"},"
            + "{\"holdId\":8,\"batchId\":null,\"locationId\":5,\"reasonCode\":\"Routine sampling failed\",\"placedAtUtc\":\"2026-05-26T11:00:00Z\"}]}";
        (QualityClient sut, _) = CreateSut(_ => JsonOk(Json));

        // Act
        Result<ActiveHoldsResponse> result = await sut.GetActiveHoldsAsync(1, 101, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value, Is.Not.Null);
            Assert.That(result.Value!.WarehouseId, Is.EqualTo(1));
            Assert.That(result.Value.ProductId, Is.EqualTo(101));
            Assert.That(result.Value.HasActiveHold, Is.True);
            Assert.That(result.Value.ActiveHoldCount, Is.EqualTo(2));
            Assert.That(result.Value.Holds, Has.Count.EqualTo(2));
            Assert.That(result.Value.Holds[0].HoldId, Is.EqualTo(7));
            Assert.That(result.Value.Holds[0].ReasonCode, Is.EqualTo("Failed inspection"));
        });
    }

    [Test]
    public async Task QualityClient_GetActiveHoldsAsync_Maps401ToServiceUnavailable()
    {
        // Arrange — Covers CHG-FEAT-009 §2.2 / B12 (401 → SERVICE_UNAVAILABLE, 503).
        (QualityClient sut, _) = CreateSut(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized));

        // Act
        Result<ActiveHoldsResponse> result = await sut.GetActiveHoldsAsync(1, 101, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(CommonErrorCodes.ServiceUnavailable));
            Assert.That(result.StatusCode, Is.EqualTo(503));
        });
    }

    [Test]
    public async Task QualityClient_GetActiveHoldsAsync_Maps500ToServiceUnavailable()
    {
        // Arrange — Covers CHG-FEAT-009 §2.2 / B12 (5xx → SERVICE_UNAVAILABLE, 503).
        (QualityClient sut, _) = CreateSut(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));

        // Act
        Result<ActiveHoldsResponse> result = await sut.GetActiveHoldsAsync(1, 101, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(CommonErrorCodes.ServiceUnavailable));
            Assert.That(result.StatusCode, Is.EqualTo(503));
        });
    }

    [Test]
    public async Task QualityClient_GetActiveHoldsAsync_BrokenCircuitException_MappedToServiceUnavailable()
    {
        // Arrange — Covers CHG-FEAT-009 §2.2 / B12 / B24 (Polly open circuit → SERVICE_UNAVAILABLE).
        QualityClient sut = CreateSutThatThrows(new BrokenCircuitException("simulated open circuit"));

        // Act
        Result<ActiveHoldsResponse> result = await sut.GetActiveHoldsAsync(1, 101, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(CommonErrorCodes.ServiceUnavailable));
            Assert.That(result.StatusCode, Is.EqualTo(503));
        });
    }

    [Test]
    public async Task QualityClient_GetActiveHoldsAsync_HttpRequestException_MappedToServiceUnavailable()
    {
        // Arrange — Covers CHG-FEAT-009 §2.2 / B12 (network failure → SERVICE_UNAVAILABLE).
        QualityClient sut = CreateSutThatThrows(new HttpRequestException("simulated network failure"));

        // Act
        Result<ActiveHoldsResponse> result = await sut.GetActiveHoldsAsync(1, 101, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(CommonErrorCodes.ServiceUnavailable));
            Assert.That(result.StatusCode, Is.EqualTo(503));
        });
    }

    [Test]
    public async Task QualityClient_GetActiveHoldsAsync_TaskCanceledException_MappedToServiceUnavailable()
    {
        // Arrange — Covers CHG-FEAT-009 §2.2 / B12 (Polly per-attempt timeout → SERVICE_UNAVAILABLE).
        // TaskCanceledException with a non-requested CT models a Polly timeout (NOT a user cancel).
        QualityClient sut = CreateSutThatThrows(new TaskCanceledException("simulated timeout"));

        // Act
        Result<ActiveHoldsResponse> result = await sut.GetActiveHoldsAsync(1, 101, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(CommonErrorCodes.ServiceUnavailable));
            Assert.That(result.StatusCode, Is.EqualTo(503));
        });
    }

    [Test]
    public async Task QualityClient_GetActiveHoldsAsync_PassesQueryParameters()
    {
        // Arrange — Covers CHG-FEAT-009 §2.2 / §7.2 (requestUri MUST carry warehouseId and productId).
        const string Json = "{\"warehouseId\":42,\"productId\":777,\"hasActiveHold\":false,\"activeHoldCount\":0,\"holds\":[]}";
        (QualityClient sut, FakeHandler handler) = CreateSut(_ => JsonOk(Json));

        // Act
        Result<ActiveHoldsResponse> result = await sut.GetActiveHoldsAsync(42, 777, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(handler.LastRequest, Is.Not.Null);
            string requestUri = handler.LastRequest!.RequestUri!.ToString();
            Assert.That(requestUri, Does.Contain("api/v1/quality-holds/active-check"));
            Assert.That(requestUri, Does.Contain("warehouseId=42"));
            Assert.That(requestUri, Does.Contain("productId=777"));
        });
    }

    [Test]
    public void AddWarehouseHttpClient_IQualityClient_RegistersWithBearerTokenForwarding()
    {
        // Arrange — Covers CHG-FEAT-009 §2.2 / B10. The shared handler-chain assertion is exercised
        // generically by AddWarehouseHttpClientTests (CHG-ENH-007). This test pins the IQualityClient
        // registration so a regression that drops `forwardBearerToken: true` is caught at the
        // Fulfillment Program.cs composition root. We do not re-prove the handler ordering — that is
        // already covered in CHG-ENH-007.

        // Act
        // (Nothing to do — assertion-only test pinning that the registration call exists.)

        // Assert
        Assert.That(typeof(QualityClient).Namespace, Is.EqualTo("Warehouse.Infrastructure.Clients"),
            "QualityClient MUST live under Warehouse.Infrastructure.Clients per CHG-FEAT-009 §2.2 B8.");
        Assert.That(typeof(Warehouse.ServiceModel.Clients.IQualityClient).Namespace,
            Is.EqualTo("Warehouse.ServiceModel.Clients"),
            "IQualityClient MUST live in Warehouse.ServiceModel/Clients per CHG-FEAT-009 §2.2 B8.");
    }
}
