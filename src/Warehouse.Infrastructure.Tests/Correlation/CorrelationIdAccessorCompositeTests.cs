using Microsoft.AspNetCore.Http;
using Moq;
using Warehouse.Infrastructure.Correlation;
using Warehouse.Infrastructure.Middleware;

namespace Warehouse.Infrastructure.Tests.Correlation;

/// <summary>
/// Unit tests for the composite <see cref="CorrelationIdAccessor"/> introduced by CHG-ENH-008
/// that prefers an <see cref="IMutableCorrelationIdAccessor"/> over the HTTP context fallback.
/// <para>Links to specification CHG-ENH-008 §2.3 B17, B18.</para>
/// </summary>
[TestFixture]
[Category("CHG-ENH-008")]
public sealed class CorrelationIdAccessorCompositeTests
{
    private Mock<IHttpContextAccessor> _mockHttpContextAccessor = null!;
    private MutableCorrelationIdAccessor _mutable = null!;
    private DefaultHttpContext _httpContext = null!;

    [SetUp]
    public void SetUp()
    {
        _mockHttpContextAccessor = new Mock<IHttpContextAccessor>();
        _mutable = new MutableCorrelationIdAccessor();
        _httpContext = new DefaultHttpContext();
    }

    [Test]
    public void CorrelationIdAccessor_PrefersMutableOverHttpContext()
    {
        // Arrange — Covers CHG-ENH-008 §2.3 Rule B18 (mutable accessor wins inside consume scopes even if an HTTP context value is present).
        _mutable.CorrelationId = "mut-1";
        _httpContext.Items[CorrelationIdMiddleware.ItemKey] = "http-1";
        _mockHttpContextAccessor.SetupGet(a => a.HttpContext).Returns(_httpContext);

        CorrelationIdAccessor sut = new(_mockHttpContextAccessor.Object, _mutable);

        // Act
        string? result = sut.CorrelationId;

        // Assert
        Assert.That(result, Is.EqualTo("mut-1"));
    }

    [Test]
    public void CorrelationIdAccessor_FallsBackToHttpContextWhenMutableIsNull()
    {
        // Arrange — Covers CHG-ENH-008 §2.3 Rule B17 (composite falls back to HttpContext.Items when mutable holds no value, preserving HTTP request behavior).
        _mutable.CorrelationId = null;
        _httpContext.Items[CorrelationIdMiddleware.ItemKey] = "http-1";
        _mockHttpContextAccessor.SetupGet(a => a.HttpContext).Returns(_httpContext);

        CorrelationIdAccessor sut = new(_mockHttpContextAccessor.Object, _mutable);

        // Act
        string? result = sut.CorrelationId;

        // Assert
        Assert.That(result, Is.EqualTo("http-1"));
    }

    [Test]
    public void CorrelationIdAccessor_ReturnsNullWhenBothSourcesEmpty()
    {
        // Arrange — Covers CHG-ENH-008 §2.3 sanity (background tasks outside any HTTP or consume scope yield null, preserving the existing fallback semantics).
        _mutable.CorrelationId = null;
        _mockHttpContextAccessor.SetupGet(a => a.HttpContext).Returns((HttpContext?)null);

        CorrelationIdAccessor sut = new(_mockHttpContextAccessor.Object, _mutable);

        // Act
        string? result = sut.CorrelationId;

        // Assert
        Assert.That(result, Is.Null);
    }
}
