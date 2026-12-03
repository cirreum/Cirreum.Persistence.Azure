namespace Cirreum.Persistence.Azure.Tests;

using Cirreum.Persistence;
using Cirreum.Persistence.Internal;
using Cirreum.Persistence.Internal.Resolvers;

public class ContainerDefinitionRegistryTests {

	private static ContainerDefinition Define<TEntity>() where TEntity : IEntity =>
		ContainerDefinition.From(ContainerPropertiesResolver.GetContainerProperties<TEntity>());

	[Fact]
	public void Entities_sharing_a_base_record_agree() {

		var registry = new ContainerDefinitionRegistry();
		registry.EnsureAgreement("default", typeof(SmsMessageEntity), Define<SmsMessageEntity>());

		var act = () => registry.EnsureAgreement("default", typeof(EmailMessageEntity), Define<EmailMessageEntity>());

		act.Should().NotThrow();
	}

	[Fact]
	public void The_same_entity_can_be_resolved_again() {

		var registry = new ContainerDefinitionRegistry();
		registry.EnsureAgreement("default", typeof(AuditEntity), Define<AuditEntity>());

		var act = () => registry.EnsureAgreement("default", typeof(AuditEntity), Define<AuditEntity>());

		act.Should().NotThrow();
	}

	[Fact]
	public void A_different_time_to_live_for_the_same_container_throws_naming_both_entities() {

		var registry = new ContainerDefinitionRegistry();
		registry.EnsureAgreement("default", typeof(AuditEntity), Define<AuditEntity>());

		var act = () => registry.EnsureAgreement("default", typeof(AuditSummaryEntity), Define<AuditSummaryEntity>());

		act.Should().Throw<InvalidOperationException>()
			.Which.Message.Should()
			.Contain(typeof(AuditEntity).FullName).And
			.Contain(typeof(AuditSummaryEntity).FullName).And
			.Contain("'audit'").And
			.Contain("time-to-live").And
			.NotContain("partition key path").And
			.NotContain("indexing policy");
	}

	[Fact]
	public void The_conflict_is_reported_whichever_entity_is_resolved_first() {

		var registry = new ContainerDefinitionRegistry();
		registry.EnsureAgreement("default", typeof(AuditSummaryEntity), Define<AuditSummaryEntity>());

		var act = () => registry.EnsureAgreement("default", typeof(AuditEntity), Define<AuditEntity>());

		act.Should().Throw<InvalidOperationException>();
	}

	[Fact]
	public void A_different_partition_key_and_indexing_policy_are_both_reported() {

		var registry = new ContainerDefinitionRegistry();
		registry.EnsureAgreement("default", typeof(AuditEntity), Define<AuditEntity>());

		var act = () => registry.EnsureAgreement("default", typeof(AuditDetailEntity), Define<AuditDetailEntity>());

		act.Should().Throw<InvalidOperationException>()
			.Which.Message.Should()
			.Contain("partition key path").And
			.Contain("indexing policy").And
			.NotContain("time-to-live");
	}

	[Fact]
	public void A_rejected_entity_keeps_being_rejected() {

		var registry = new ContainerDefinitionRegistry();
		registry.EnsureAgreement("default", typeof(AuditEntity), Define<AuditEntity>());
		var act = () => registry.EnsureAgreement("default", typeof(AuditSummaryEntity), Define<AuditSummaryEntity>());

		act.Should().Throw<InvalidOperationException>();
		act.Should().Throw<InvalidOperationException>();
	}

	[Fact]
	public void The_same_container_name_under_another_service_key_is_independent() {

		var registry = new ContainerDefinitionRegistry();
		registry.EnsureAgreement("primary", typeof(AuditEntity), Define<AuditEntity>());

		var act = () => registry.EnsureAgreement("secondary", typeof(AuditSummaryEntity), Define<AuditSummaryEntity>());

		act.Should().NotThrow();
	}

	[Theory]
	[InlineData(null, "off")]
	[InlineData(-1, "on with no default")]
	[InlineData(3600, "on with a default of 3600 seconds")]
	public void Time_to_live_is_described_in_words(int? value, string expected) {

		ContainerDefinition.DescribeTimeToLive(value).Should().Be(expected);
	}

}
