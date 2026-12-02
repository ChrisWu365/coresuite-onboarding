using CoreSuite.Modules.Hr.Sites;

namespace CoreSuite.UnitTests;

public class SiteTests
{
    [Fact]
    public void New_site_is_active_and_has_an_id()
    {
        var site = new Site("Head Office", "1 Queen Street, Auckland");

        Assert.NotEqual(Guid.Empty, site.Id);
        Assert.Equal("Head Office", site.Name);
        Assert.Equal("1 Queen Street, Auckland", site.Address);
        Assert.True(site.IsActive);
    }

    [Fact]
    public void Each_new_site_gets_its_own_id()
    {
        Assert.NotEqual(new Site("A", null).Id, new Site("B", null).Id);
    }

    [Fact]
    public void Name_and_address_are_trimmed()
    {
        var site = new Site("  Head Office  ", "  1 Queen Street  ");

        Assert.Equal("Head Office", site.Name);
        Assert.Equal("1 Queen Street", site.Address);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_missing_address_is_stored_as_empty(string? address)
    {
        var site = new Site("Head Office", address);

        Assert.Equal(string.Empty, site.Address);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_name_is_rejected(string name)
    {
        Assert.Throws<ArgumentException>(() => new Site(name, "Somewhere"));
    }

    [Fact]
    public void A_null_name_is_rejected()
    {
        Assert.Throws<ArgumentNullException>(() => new Site(null!, "Somewhere"));
    }

    [Fact]
    public void Name_accepts_the_maximum_length_and_rejects_one_more()
    {
        var site = new Site(new string('n', Site.NameMaxLength), null);

        Assert.Equal(Site.NameMaxLength, site.Name.Length);
        var exception = Assert.Throws<ArgumentException>(() => new Site(new string('n', Site.NameMaxLength + 1), null));
        Assert.Equal("name", exception.ParamName);
    }

    [Fact]
    public void Name_length_is_measured_after_trimming()
    {
        var site = new Site($"  {new string('n', Site.NameMaxLength)}  ", null);

        Assert.Equal(Site.NameMaxLength, site.Name.Length);
    }

    [Fact]
    public void Address_accepts_the_maximum_length_and_rejects_one_more()
    {
        var site = new Site("Head Office", new string('a', Site.AddressMaxLength));

        Assert.Equal(Site.AddressMaxLength, site.Address.Length);
        var exception = Assert.Throws<ArgumentException>(
            () => new Site("Head Office", new string('a', Site.AddressMaxLength + 1)));
        Assert.Equal("address", exception.ParamName);
    }

    [Fact]
    public void Update_replaces_name_and_address_and_keeps_identity_and_status()
    {
        var site = new Site("Head Office", "1 Queen Street");
        var id = site.Id;
        site.Deactivate();

        site.Update("Depot", "2 King Street");

        Assert.Equal(id, site.Id);
        Assert.Equal("Depot", site.Name);
        Assert.Equal("2 King Street", site.Address);
        Assert.False(site.IsActive);
    }

    [Theory]
    [InlineData("", "2 King Street")]
    [InlineData("   ", "2 King Street")]
    public void A_rejected_update_changes_nothing(string name, string address)
    {
        var site = new Site("Head Office", "1 Queen Street");

        Assert.Throws<ArgumentException>(() => site.Update(name, address));

        Assert.Equal("Head Office", site.Name);
        Assert.Equal("1 Queen Street", site.Address);
    }

    [Fact]
    public void An_update_with_a_too_long_address_does_not_change_the_name()
    {
        var site = new Site("Head Office", "1 Queen Street");

        Assert.Throws<ArgumentException>(() => site.Update("Depot", new string('a', Site.AddressMaxLength + 1)));

        Assert.Equal("Head Office", site.Name);
        Assert.Equal("1 Queen Street", site.Address);
    }

    [Fact]
    public void Deactivate_and_activate_toggle_the_flag_and_are_idempotent()
    {
        var site = new Site("Head Office", null);

        site.Deactivate();
        Assert.False(site.IsActive);
        site.Deactivate();
        Assert.False(site.IsActive);

        site.Activate();
        Assert.True(site.IsActive);
        site.Activate();
        Assert.True(site.IsActive);
    }
}
