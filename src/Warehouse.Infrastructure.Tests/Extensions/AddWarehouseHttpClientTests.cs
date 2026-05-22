using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Warehouse.Infrastructure.Authorization;
using Warehouse.Infrastructure.Extensions;
using Warehouse.Infrastructure.Http;

namespace Warehouse.Infrastructure.Tests.Extensions;

/// <summary>
/// Tests for <see cref="ServiceCollectionExtensions.AddWarehouseHttpClient{TClient, TImplementation}"/>
/// verifying that the optional <c>forwardBearerToken</c> flag wires <see cref="BearerTokenForwardingHandler"/>
/// onto the typed client pipeline (or omits it when false). See CHG-ENH-007 §7.4.
/// </summary>
[TestFixture]
[Category("CHG-ENH-007")]
public sealed class AddWarehouseHttpClientTests
{
    /// <summary>
    /// Minimal fake client interface used to exercise the extension's generic registration without
    /// pulling in production clients (whose handlers must remain inside Warehouse.Infrastructure).
    /// </summary>
    public interface IFakeClient
    {
        /// <summary>Returns the typed <see cref="HttpClient"/> the framework injected, for handler-chain inspection.</summary>
        HttpClient Client { get; }
    }

    /// <summary>Concrete fake client implementation injected by <see cref="IHttpClientFactory"/>.</summary>
    public sealed class FakeClient : IFakeClient
    {
        /// <inheritdoc />
        public HttpClient Client { get; }

        /// <summary>Initializes a new instance with the typed HTTP client injected by the framework.</summary>
        public FakeClient(HttpClient httpClient)
        {
            Client = httpClient;
        }
    }

    private static IServiceProvider BuildProvider(bool forwardBearerToken)
    {
        ServiceCollection services = new();
        ConfigurationBuilder configBuilder = new();
        IConfiguration configuration = configBuilder.Build();
        services.AddSingleton(configuration);
        services.AddCorrelationId();
        services.AddWarehouseHttpClient<IFakeClient, FakeClient>(
            baseAddress: "http://example.test",
            forwardBearerToken: forwardBearerToken);
        return services.BuildServiceProvider();
    }

    /// <summary>
    /// Walks the <see cref="HttpMessageHandler"/> chain that an
    /// <see cref="IHttpClientFactory"/> built and reports the runtime types in order.
    /// </summary>
    private static IReadOnlyList<Type> CollectHandlerTypes(IServiceProvider provider)
    {
        IHttpClientFactory factory = provider.GetRequiredService<IHttpClientFactory>();
        HttpMessageHandler? root = factory.CreateClient(nameof(IFakeClient)) is HttpClient
            ? provider.GetRequiredService<IHttpMessageHandlerFactory>()
                .CreateHandler(nameof(IFakeClient))
            : null;

        List<Type> chain = [];
        HttpMessageHandler? current = root;
        while (current is DelegatingHandler dh)
        {
            chain.Add(dh.GetType());
            current = dh.InnerHandler;
        }
        if (current is not null)
            chain.Add(current.GetType());
        return chain;
    }

    [Test]
    public void AddWarehouseHttpClient_WiresBearerForwardingHandler_WhenForwardBearerTokenTrue()
    {
        // Arrange
        IServiceProvider provider = BuildProvider(forwardBearerToken: true);

        // Act
        IReadOnlyList<Type> chain = CollectHandlerTypes(provider);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(chain, Has.Some.EqualTo(typeof(BearerTokenForwardingHandler)),
                "BearerTokenForwardingHandler MUST be in the chain when forwardBearerToken: true.");
            Assert.That(chain, Has.Some.EqualTo(typeof(CorrelationIdDelegatingHandler)),
                "CorrelationIdDelegatingHandler MUST always be in the chain.");
            int correlationIndex = -1;
            int bearerIndex = -1;
            for (int i = 0; i < chain.Count; i++)
            {
                if (chain[i] == typeof(CorrelationIdDelegatingHandler)) correlationIndex = i;
                if (chain[i] == typeof(BearerTokenForwardingHandler)) bearerIndex = i;
            }
            Assert.That(correlationIndex, Is.GreaterThanOrEqualTo(0));
            Assert.That(bearerIndex, Is.GreaterThan(correlationIndex),
                "BearerTokenForwardingHandler MUST be chained AFTER CorrelationIdDelegatingHandler (between correlation and the resilience handler).");
        });
    }

    [Test]
    public void AddWarehouseHttpClient_OmitsBearerForwardingHandler_WhenForwardBearerTokenFalse()
    {
        // Arrange
        IServiceProvider provider = BuildProvider(forwardBearerToken: false);

        // Act
        IReadOnlyList<Type> chain = CollectHandlerTypes(provider);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(chain, Has.None.EqualTo(typeof(BearerTokenForwardingHandler)),
                "BearerTokenForwardingHandler MUST NOT appear in the chain when forwardBearerToken is omitted.");
            Assert.That(chain, Has.Some.EqualTo(typeof(CorrelationIdDelegatingHandler)),
                "CorrelationIdDelegatingHandler MUST always be in the chain.");
        });
    }
}
