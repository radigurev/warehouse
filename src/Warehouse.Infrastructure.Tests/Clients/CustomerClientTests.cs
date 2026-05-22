using System.Net;
using System.Text;
using Polly.CircuitBreaker;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.Infrastructure.Clients;
using Warehouse.ServiceModel.DTOs.Customers;

namespace Warehouse.Infrastructure.Tests.Clients;

/// <summary>
/// Tests for <see cref="CustomerClient"/> verifying the HTTP-to-<see cref="Result{T}"/> translation of
/// downstream Customers.API responses. The HTTP transport is faked via a custom
/// <see cref="HttpMessageHandler"/> so no network or downstream service is needed.
/// See CHG-ENH-007 §2.2 / §7.1.
/// </summary>
[TestFixture]
[Category("CHG-ENH-007")]
public sealed class CustomerClientTests
{
    /// <summary>
    /// Inner handler that returns a pre-configured response (or throws an exception) for any request,
    /// used to exercise the status-code-to-Result mapping and timeout fall-through.
    /// </summary>
    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _factory;
        private readonly Exception? _throwInstead;

        /// <summary>Initializes a new instance that returns responses from the factory.</summary>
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
            if (_throwInstead is not null)
                throw _throwInstead;
            return Task.FromResult(_factory(request));
        }
    }

    private static CustomerClient CreateSut(Func<HttpRequestMessage, HttpResponseMessage> factory)
    {
        FakeHandler handler = new(factory);
        HttpClient httpClient = new(handler) { BaseAddress = new Uri("http://customers.test/") };
        return new CustomerClient(httpClient);
    }

    private static CustomerClient CreateSutThatThrows(Exception ex)
    {
        FakeHandler handler = new(ex);
        HttpClient httpClient = new(handler) { BaseAddress = new Uri("http://customers.test/") };
        return new CustomerClient(httpClient);
    }

    [Test]
    public async Task CustomerClient_GetByIdAsync_Maps404_ToCustomerNotFound()
    {
        // Arrange
        CustomerClient sut = CreateSut(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        // Act
        Result<CustomerDetailDto> result = await sut.GetByIdAsync(99, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(CustomerErrorCodes.CustomerNotFound));
            Assert.That(result.StatusCode, Is.EqualTo(404));
        });
    }

    [Test]
    public async Task CustomerClient_GetByIdAsync_Maps200WithInactiveCustomer_ReturnsSuccessWithActiveFalse()
    {
        // Arrange — the client itself MUST NOT interpret "inactive" as a failure; the calling service does.
        const string Json = """
            {
              "id": 5,
              "code": "C-5",
              "name": "Inactive Customer",
              "isActive": false,
              "createdAtUtc": "2026-01-01T00:00:00Z",
              "addresses": [],
              "phones": [],
              "emails": [],
              "accounts": []
            }
            """;
        CustomerClient sut = CreateSut(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(Json, Encoding.UTF8, "application/json")
        });

        // Act
        Result<CustomerDetailDto> result = await sut.GetByIdAsync(5, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value, Is.Not.Null);
            Assert.That(result.Value!.IsActive, Is.False);
            Assert.That(result.Value.Id, Is.EqualTo(5));
        });
    }

    [Test]
    public async Task CustomerClient_GetByIdAsync_MapsTimeout_ToServiceUnavailable()
    {
        // Arrange — the standard resilience handler throws TaskCanceledException for attempt/total timeouts.
        // The client maps that to SERVICE_UNAVAILABLE provided the caller did NOT cancel.
        CustomerClient sut = CreateSutThatThrows(new TaskCanceledException("simulated downstream timeout"));

        // Act
        Result<CustomerDetailDto> result = await sut.GetByIdAsync(1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(CommonErrorCodes.ServiceUnavailable));
            Assert.That(result.StatusCode, Is.EqualTo(503));
        });
    }

    [Test]
    public async Task CustomerClient_GetByIdAsync_MapsBrokenCircuitException_ToServiceUnavailable()
    {
        // Arrange — Polly's circuit breaker raises BrokenCircuitException once the circuit is open;
        // the client MUST translate that to SERVICE_UNAVAILABLE (503) per CHG-ENH-007 B17.
        CustomerClient sut = CreateSutThatThrows(new BrokenCircuitException("simulated open circuit"));

        // Act
        Result<CustomerDetailDto> result = await sut.GetByIdAsync(1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(CommonErrorCodes.ServiceUnavailable));
            Assert.That(result.StatusCode, Is.EqualTo(503));
        });
    }

    [Test]
    public async Task CustomerClient_GetByIdAsync_MapsHttpRequestException_ToServiceUnavailable()
    {
        // Arrange — network-class failures surface as HttpRequestException; the client MUST translate
        // them to SERVICE_UNAVAILABLE (503) per CHG-ENH-007 B10.
        CustomerClient sut = CreateSutThatThrows(new HttpRequestException("simulated network failure"));

        // Act
        Result<CustomerDetailDto> result = await sut.GetByIdAsync(1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(CommonErrorCodes.ServiceUnavailable));
            Assert.That(result.StatusCode, Is.EqualTo(503));
        });
    }
}
