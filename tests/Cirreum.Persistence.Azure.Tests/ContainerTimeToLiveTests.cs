namespace Cirreum.Persistence.Azure.Tests;

using Cirreum.Persistence.Internal.Resolvers;

public class ContainerTimeToLiveTests {

	[Fact]
	public void TimeToLive_entity_without_attribute_enables_time_to_live_with_no_default() {

		ContainerPropertiesResolver.GetContainerProperties<AuditEntity>()
			.DefaultTimeToLive.Should().Be(-1);
	}

	[Fact]
	public void Attribute_sets_the_container_default_in_seconds() {

		ContainerPropertiesResolver.GetContainerProperties<AuditSummaryEntity>()
			.DefaultTimeToLive.Should().Be(30 * 86400);
	}

	[Fact]
	public void Attribute_applies_to_an_entity_that_is_not_a_time_to_live_entity() {

		ContainerPropertiesResolver.GetContainerProperties<SessionEntity>()
			.DefaultTimeToLive.Should().Be(12 * 3600);
	}

	[Fact]
	public void Entity_with_neither_leaves_time_to_live_off() {

		ContainerPropertiesResolver.GetContainerProperties<PlainEntity>()
			.DefaultTimeToLive.Should().BeNull();
	}

	[Fact]
	public void Attribute_on_a_base_record_is_inherited() {

		var sms = ContainerPropertiesResolver.GetContainerProperties<SmsMessageEntity>();
		var email = ContainerPropertiesResolver.GetContainerProperties<EmailMessageEntity>();

		sms.Id.Should().Be("messages");
		email.Id.Should().Be("messages");
		sms.PartitionKeyPath.Should().Be("/partition");
		email.PartitionKeyPath.Should().Be("/partition");
		sms.DefaultTimeToLive.Should().Be(730 * 86400);
		email.DefaultTimeToLive.Should().Be(730 * 86400);
	}

}
