using MobileBuyback.Api.Auth;
using Xunit;

namespace MobileBuyback.Tests.Admin;

public class LockoutPolicyTests
{
    private static readonly DateTime Now = new(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc);

    [Fact] public void Failures_below_the_limit_do_not_lock()
    {
        var (failures, locked) = LockoutPolicy.RegisterFailure(3, Now);
        Assert.Equal(4, failures);
        Assert.Null(locked);
    }

    [Fact] public void Fifth_failure_locks_for_fifteen_minutes_and_resets_the_counter()
    {
        var (failures, locked) = LockoutPolicy.RegisterFailure(4, Now);
        Assert.Equal(0, failures);
        Assert.Equal(Now.AddMinutes(15), locked);
    }

    [Fact] public void Lock_is_active_until_the_lock_time_passes()
    {
        Assert.True(LockoutPolicy.IsLocked(Now.AddMinutes(1), Now));
        Assert.False(LockoutPolicy.IsLocked(Now, Now));
        Assert.False(LockoutPolicy.IsLocked(null, Now));
    }
}

public class PasswordPolicyTests
{
    [Fact] public void Strong_enough_password_is_accepted() => Assert.Empty(PasswordPolicy.Validate("Shop2026Owner"));
    [Fact] public void Too_short_is_rejected() => Assert.True(PasswordPolicy.Validate("Ab1").Count >= 1);
    [Fact] public void Needs_a_letter_and_a_number()
    {
        Assert.Equal(1, PasswordPolicy.Validate("1234567890123").Count);
        Assert.Equal(1, PasswordPolicy.Validate("abcdefghijklm").Count);
    }
    [Fact] public void Empty_and_null_are_rejected()
    {
        Assert.True(PasswordPolicy.Validate("").Count > 0);
        Assert.True(PasswordPolicy.Validate(null).Count > 0);
    }
}
