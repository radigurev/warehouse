using System.Net;
using System.Text;
using Polly.CircuitBreaker;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.Infrastructure.Clients;
using Warehouse.ServiceModel.DTOs.Inventory;

namespace Warehouse.Infrastructure.Tests.Clients;

/// <summary>
/// Tests for <see cref="InventoryClient"/> verifying the HTTP-to-<see cref="Result{T}"/> translation
/// of downstream Inventory.API responses. The HTTP transport is faked via a custom
/// <see cref="HttpMessageHandler"/> so no network or downstream service is needed.
/// See CHG-ENH-007 §2.2 / §7.1.
/// </summary>
[TestFixture]
[Category("CHG-ENH-007")]
public sealed class InventoryClientTests
{
    /// <summary>
    /// Inner handler that returns a pre-configured response (or throws a supplied exception) for
    /// any request, used to exercise the status-code-to-Result mapping and exception fall-through
    /// without standing up a real HTTP server.
    /// </summary>
    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _factory;
        private readonly Exception? _throwInstead;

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
            if (_throwInstead is not null)
                throw _throwInstead;
            return Task.FromResult(_factory(request));
        }
    }

    private static InventoryClient CreateSut(Func<HttpRequestMessage, HttpResponseMessage> factory)
    {
        FakeHandler handler = new(factory);
        HttpClient httpClient = new(handler) { BaseAddress = new Uri("http://inventory.test/") };
        return new InventoryClient(httpClient);
    }

    private static InventoryClient CreateSutThatThrows(Exception ex)
    {
        FakeHandler handler = new(ex);
        HttpClient httpClient = new(handler) { BaseAddress = new Uri("http://inventory.test/") };
        return new InventoryClient(httpClient);
    }

    private static HttpResponseMessage JsonOk(string body)
        => new(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };

    [Test]
    public async Task InventoryClient_GetAvailableStockAsync_MapsDownstream401_ToServiceUnavailable()
    {
        // Arrange
        InventoryClient sut = CreateSut(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized));

        // Act
        Result<StockAvailabilityResponse> result = await sut.GetAvailableStockAsync(1, 100, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(CommonErrorCodes.ServiceUnavailable));
            Assert.That(result.StatusCode, Is.EqualTo(503));
        });
    }

    [Test]
    public async Task InventoryClient_GetAvailableStockAsync_MapsDownstream5xx_ToServiceUnavailable()
    {
        // Arrange
        InventoryClient sut = CreateSut(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        // Act
        Result<StockAvailabilityResponse> result = await sut.GetAvailableStockAsync(1, 100, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(CommonErrorCodes.ServiceUnavailable));
            Assert.That(result.StatusCode, Is.EqualTo(503));
        });
    }

    [Test]
    public async Task InventoryClient_GetAvailableStockAsync_Maps200_ToSuccess()
    {
        // Arrange
        const string Json = "{\"warehouseId\":7,\"productId\":42,\"totalAvailableQuantity\":123.50}";
        InventoryClient sut = CreateSut(_ => JsonOk(Json));

        // Act
        Result<StockAvailabilityResponse> result = await sut.GetAvailableStockAsync(7, 42, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value, Is.Not.Null);
            Assert.That(result.Value!.WarehouseId, Is.EqualTo(7));
            Assert.That(result.Value.ProductId, Is.EqualTo(42));
            Assert.That(result.Value.TotalAvailableQuantity, Is.EqualTo(123.50m));
        });
    }

    [Test]
    public async Task InventoryClient_WarehouseExistsAsync_Maps404_ToInvalidWarehouse()
    {
        // Arrange
        InventoryClient sut = CreateSut(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        // Act
        Result<WarehouseDetailDto> result = await sut.GetWarehouseByIdAsync(555, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(InventoryErrorCodes.InvalidWarehouse));
            Assert.That(result.StatusCode, Is.EqualTo(400));
        });
    }

    [Test]
    public async Task InventoryClient_ProductExistsAsync_Maps404_ToInvalidProduct()
    {
        // Arrange
        InventoryClient sut = CreateSut(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        // Act
        Result<ProductDetailDto> result = await sut.GetProductByIdAsync(777, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(InventoryErrorCodes.InvalidProduct));
            Assert.That(result.StatusCode, Is.EqualTo(400));
        });
    }

    [Test]
    public async Task InventoryClient_GetAvailableStockAsync_MapsBrokenCircuitException_ToServiceUnavailable()
    {
        // Arrange — Polly's circuit breaker raises BrokenCircuitException once the circuit is open;
        // the client MUST translate that to SERVICE_UNAVAILABLE (503) per CHG-ENH-007 B17.
        InventoryClient sut = CreateSutThatThrows(new BrokenCircuitException("simulated open circuit"));

        // Act
        Result<StockAvailabilityResponse> result = await sut.GetAvailableStockAsync(1, 100, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(CommonErrorCodes.ServiceUnavailable));
            Assert.That(result.StatusCode, Is.EqualTo(503));
        });
    }

    [Test]
    public async Task InventoryClient_GetAvailableStockAsync_MapsHttpRequestException_ToServiceUnavailable()
    {
        // Arrange — network-class failures surface as HttpRequestException; the client MUST translate
        // them to SERVICE_UNAVAILABLE (503) per CHG-ENH-007 B10.
        InventoryClient sut = CreateSutThatThrows(new HttpRequestException("simulated network failure"));

        // Act
        Result<StockAvailabilityResponse> result = await sut.GetAvailableStockAsync(1, 100, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(CommonErrorCodes.ServiceUnavailable));
            Assert.That(result.StatusCode, Is.EqualTo(503));
        });
    }

    [Test]
    public async Task GetBomByIdAsync_Maps200_ToSuccess()
    {
        // Arrange — minimal BomDetailDto JSON; the client uses case-insensitive deserialization.
        const string Json = "{\"id\":7,\"parentProductId\":100,\"parentProductName\":\"Parent\",\"name\":\"BOM-A\",\"isActive\":true,\"createdAtUtc\":\"2026-05-22T00:00:00Z\",\"lines\":[]}";
        InventoryClient sut = CreateSut(_ => JsonOk(Json));

        // Act
        Result<BomDetailDto> result = await sut.GetBomByIdAsync(7, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value, Is.Not.Null);
            Assert.That(result.Value!.Id, Is.EqualTo(7));
            Assert.That(result.Value.ParentProductId, Is.EqualTo(100));
        });
    }

    [Test]
    public async Task GetBomByIdAsync_Maps404_ToBomNotFound()
    {
        // Arrange
        InventoryClient sut = CreateSut(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        // Act
        Result<BomDetailDto> result = await sut.GetBomByIdAsync(999, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(InventoryErrorCodes.BomNotFound));
            Assert.That(result.StatusCode, Is.EqualTo(404));
        });
    }

    [Test]
    public async Task GetBomByIdAsync_MapsTimeout_ToServiceUnavailable()
    {
        // Arrange — TaskCanceledException with a non-requested CT models a Polly timeout.
        InventoryClient sut = CreateSutThatThrows(new TaskCanceledException("simulated timeout"));

        // Act
        Result<BomDetailDto> result = await sut.GetBomByIdAsync(123, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(CommonErrorCodes.ServiceUnavailable));
            Assert.That(result.StatusCode, Is.EqualTo(503));
        });
    }

    [Test]
    public async Task InventoryClient_GetAvailableStockAsync_Maps200WithZero_ToSuccess()
    {
        // Arrange — a 200 OK with totalAvailableQuantity == 0 MUST surface as Result.Success so the
        // calling service compares 0 < demand itself and emits INSUFFICIENT_STOCK rather than treating
        // the response as a NOT_FOUND. See CHG-ENH-007 §7.1 (zero stock is success, not 404).
        const string Json = "{\"warehouseId\":1,\"productId\":1,\"totalAvailableQuantity\":0}";
        InventoryClient sut = CreateSut(_ => JsonOk(Json));

        // Act
        Result<StockAvailabilityResponse> result = await sut.GetAvailableStockAsync(1, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value, Is.Not.Null);
            Assert.That(result.Value!.WarehouseId, Is.EqualTo(1));
            Assert.That(result.Value.ProductId, Is.EqualTo(1));
            Assert.That(result.Value.TotalAvailableQuantity, Is.EqualTo(0m));
        });
    }
}
