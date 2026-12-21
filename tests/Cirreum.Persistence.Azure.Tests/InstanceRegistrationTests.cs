namespace Cirreum.Persistence.Azure.Tests;

using Cirreum.Persistence;
using Cirreum.Persistence.Configuration;
using Cirreum.Persistence.Extensions.Hosting;
using Cirreum.Persistence.Health;
using Cirreum.Persistence.Internal.Providers;
using Cirreum.Security;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

public sealed class InstanceRegistrationTests {

	private const string Connection = "AccountEndpoint=https://localhost:8081/;AccountKey=a2V5;";

	private static IHost BuildHost(string databaseId) {
		var builder = Host.CreateEmptyApplicationBuilder(new());
		builder.Services.AddSingleton(Substitute.For<IUserStateAccessor>());
		builder.Services.AddSingleton(Substitute.For<IDateTimeClock>());
		builder.AddCosmosDb("default", settings => {
			settings.Name = "default";
			settings.ConnectionString = Connection;
			settings.DatabaseId = databaseId;
			settings.IsAutoResourceCreationEnabled = false;
		});
		return builder.Build();
	}

	[Fact]
	public void Two_hosts_in_one_process_keep_their_own_settings() {
		using var first = BuildHost("first-db");
		using var second = BuildHost("second-db");

		Settings(first).DatabaseId.Should().Be("first-db");
		Settings(second).DatabaseId.Should().Be("second-db");

		static AzureCosmosInstanceSettings Settings(IHost host) {
			using var scope = host.Services.CreateScope();
			return scope.ServiceProvider.GetRequiredKeyedService<IRepository<PlainEntity>>("default")
				.Should().BeOfType<DefaultRepository<PlainEntity>>().Subject.Settings;
		}
	}

	[Fact]
	public async Task Each_instance_has_its_own_health_result() {
		using var cache = new MemoryCache(new MemoryCacheOptions());
		var options = new AzureCosmosHealthCheckOptions { CachedResultTimeout = TimeSpan.FromMinutes(1) };
		var context = new HealthCheckContext {
			Registration = new HealthCheckRegistration("cosmos", Substitute.For<IHealthCheck>(), HealthStatus.Unhealthy, null)
		};
		using var healthy = new AzureCosmosHealthCheck("first", Provider(HealthCheckResult.Healthy()), true, cache, options);
		using var failing = new AzureCosmosHealthCheck("second", Provider(HealthCheckResult.Unhealthy()), true, cache, options);

		(await healthy.CheckHealthAsync(context)).Status.Should().Be(HealthStatus.Healthy);
		(await failing.CheckHealthAsync(context)).Status.Should().Be(HealthStatus.Unhealthy);

		static ICosmosClientProvider Provider(HealthCheckResult result) {
			var provider = Substitute.For<ICosmosClientProvider>();
			provider.UseClientAsync(Arg.Any<Func<CosmosClient, Task<HealthCheckResult>>>()).Returns(result);
			return provider;
		}
	}

}
