namespace CoreSuite.IntegrationTests;

/// <summary>The value check of the withholding tests finds a value in every form a response writes it, and never in a timestamp.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public sealed class WithholdingValueMatchTests
{
    [Theory]
    [InlineData("""{"reason":"Pay rate changed from $25.50 to $31.37."}""")]
    [InlineData("""{"payRate":25.50,"x":1}""")]
    [InlineData("""{"payRate":25.50}""")]
    [InlineData("""["25.50"]""")]
    [InlineData("""{"text":"at 25.50 per hour"}""")]
    [InlineData("""{"payRate":25.500}""")]
    public void A_value_standing_on_its_own_is_found(string body) =>
        Assert.True(WithholdingAsserts.HoldsValue(body, Worker.InvitedRate));

    [Theory]
    [InlineData("""{"createdAt":"2026-12-18T06:29:25.508989+00:00"}""")]
    [InlineData("""{"createdAt":"2026-12-18T06:29:25.50+00:00"}""")]
    [InlineData("""{"amount":125.50}""")]
    [InlineData("""{"amount":25.501}""")]
    [InlineData("""{"createdAt":"2026-12-18T06:29:25.5009+00:00"}""")]
    public void A_value_inside_a_timestamp_or_a_longer_number_is_not(string body) =>
        Assert.False(WithholdingAsserts.HoldsValue(body, Worker.InvitedRate));
}
