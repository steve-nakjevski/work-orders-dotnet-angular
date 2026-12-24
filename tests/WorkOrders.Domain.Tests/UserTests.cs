namespace WorkOrders.Domain.Tests;

public sealed class UserTests
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Only_an_active_user_can_log_in(bool isActive, bool expected)
    {
        var user = Some.Technician(isActive);

        Assert.Equal(expected, user.CanLogIn);
    }

    [Fact]
    public void A_session_stays_good_while_the_user_is_active_and_has_the_role_of_the_login()
    {
        var user = Some.Technician();

        Assert.True(user.CanKeepSession(Role.Technician));
    }

    [Fact]
    public void A_session_ends_when_the_user_is_no_longer_active()
    {
        var user = Some.Technician(isActive: false);

        Assert.False(user.CanKeepSession(Role.Technician));
    }

    [Theory]
    [InlineData(Role.Manager)]
    [InlineData(Role.Technician)]
    public void A_session_ends_when_the_user_has_another_role_than_at_the_login(Role roleAtLogin)
    {
        var user = roleAtLogin == Role.Manager ? Some.Technician() : Some.Manager();

        Assert.False(user.CanKeepSession(roleAtLogin));
    }
}
