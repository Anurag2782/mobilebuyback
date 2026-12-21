using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Invoicing;
using MobileBuyback.Api.Notifications;
using Xunit;

namespace MobileBuyback.Tests.Notifications;

public class InvoiceRulesTests
{
    [Theory]
    [InlineData(2026, 4, 1, 0, 0, "2026-27")]     // 1 April 05:30 IST
    [InlineData(2026, 12, 10, 8, 0, "2026-27")]
    [InlineData(2027, 3, 31, 12, 0, "2026-27")]
    [InlineData(2027, 3, 31, 19, 0, "2027-28")]   // 31 March 19:00 UTC = 1 April 00:30 IST: already the new year in India
    [InlineData(2027, 4, 1, 0, 0, "2027-28")]
    [InlineData(2026, 1, 15, 0, 0, "2025-26")]
    [InlineData(2099, 6, 1, 0, 0, "2099-00")]
    public void Financial_year_follows_the_Indian_April_to_March_year_in_India_time(int y, int m, int d, int h, int min, string expected) =>
        Assert.Equal(expected, InvoiceRules.FinancialYear(new DateTime(y, m, d, h, min, 0, DateTimeKind.Utc)));

    [Fact] public void Numbers_are_zero_padded_and_sequential() { Assert.Equal("MB/2026-27/00001", InvoiceRules.Number("2026-27", 1)); Assert.Equal("MB/2026-27/12345", InvoiceRules.Number("2026-27", 12345)); }

    [Fact] public void A_completed_fully_paid_request_can_be_billed() => Assert.Empty(InvoiceRules.CanIssue(RequestStatus.Completed, 15000m, 15000m, false));
    [Fact] public void A_second_bill_is_refused() => Assert.Single(InvoiceRules.CanIssue(RequestStatus.Completed, 15000m, 15000m, true));
    [Theory]
    [InlineData(RequestStatus.New)] [InlineData(RequestStatus.OfferMade)] [InlineData(RequestStatus.Accepted)] [InlineData(RequestStatus.Rejected)] [InlineData(RequestStatus.Cancelled)]
    public void Only_a_completed_purchase_can_be_billed(RequestStatus s) => Assert.Single(InvoiceRules.CanIssue(s, 15000m, 15000m, false));
    [Fact] public void Payments_must_equal_the_offer() => Assert.Single(InvoiceRules.CanIssue(RequestStatus.Completed, 15000m, 14000m, false));
    [Fact] public void A_missing_offer_cannot_be_billed() => Assert.Single(InvoiceRules.CanIssue(RequestStatus.Completed, null, 0m, false));
}

public class RecoveryRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);

    [Fact] public void Codes_have_six_digits() { for (var i = 0; i < 200; i++) { var c = RecoveryRules.NewCode(); Assert.Equal(6, c.Length); Assert.True(c.All(char.IsDigit)); } }
    [Fact] public void The_right_code_matches_and_a_wrong_one_does_not()
    {
        var h = RecoveryRules.Hash("9876543210", "042917");
        Assert.True(RecoveryRules.Matches("9876543210", "042917", h));
        Assert.True(RecoveryRules.Matches("9876543210", " 042917 ", h));          // pasted with spaces
        Assert.False(RecoveryRules.Matches("9876543210", "042918", h));
        Assert.False(RecoveryRules.Matches("9876500000", "042917", h));          // same code, other mobile
    }
    [Fact] public void The_hash_is_not_the_code() => Assert.True(!RecoveryRules.Hash("9876543210", "123456").Contains("123456") && RecoveryRules.Hash("9876543210", "123456").Length == 64);

    [Fact] public void A_first_code_may_be_sent() => Assert.True(RecoveryRules.CanSend(0, null, Now));
    [Fact] public void A_second_code_within_a_minute_is_held_back() => Assert.False(RecoveryRules.CanSend(1, Now.AddSeconds(-30), Now));
    [Fact] public void A_second_code_after_a_minute_is_allowed() => Assert.True(RecoveryRules.CanSend(1, Now.AddSeconds(-61), Now));
    [Fact] public void Five_codes_in_an_hour_is_the_limit() { Assert.True(RecoveryRules.CanSend(4, Now.AddMinutes(-5), Now)); Assert.False(RecoveryRules.CanSend(5, Now.AddMinutes(-5), Now)); }

    [Fact] public void A_fresh_unused_code_is_usable() => Assert.True(RecoveryRules.IsUsable(Now.AddMinutes(5), null, 0, Now));
    [Fact] public void An_expired_code_is_not() => Assert.False(RecoveryRules.IsUsable(Now.AddSeconds(-1), null, 0, Now));
    [Fact] public void A_used_code_is_not() => Assert.False(RecoveryRules.IsUsable(Now.AddMinutes(5), Now.AddMinutes(-1), 0, Now));
    [Fact] public void Five_wrong_tries_kill_the_code() { Assert.True(RecoveryRules.IsUsable(Now.AddMinutes(5), null, 4, Now)); Assert.False(RecoveryRules.IsUsable(Now.AddMinutes(5), null, 5, Now)); }
}

public class EmailAddressTests
{
    [Theory]
    [InlineData("asha@example.com", "asha@example.com")]
    [InlineData("  Asha.V+shop@Gmail.COM ", "asha.v+shop@gmail.com")]
    public void Good_addresses_are_cleaned_and_lower_cased(string input, string expected) { Assert.True(EmailAddress.TryNormalize(input, out var e)); Assert.Equal(expected, e); }

    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData("   ")] [InlineData("asha")] [InlineData("asha@")] [InlineData("@example.com")] [InlineData("asha@example")]
    [InlineData("a b@example.com")] [InlineData("a@example.com, b@example.com")] [InlineData("Asha <asha@example.com>")] [InlineData("asha@.com")] [InlineData("asha@example.")]
    public void Bad_addresses_are_refused(string? input) => Assert.False(EmailAddress.TryNormalize(input, out _));
}

public class EmailTemplatesTests
{
    [Fact] public void The_code_email_contains_the_code_and_the_lifetime()
    {
        var m = EmailTemplates.Otp("a@b.co", "Phone Shop", "042917", 10);
        Assert.Contains("042917", m.Subject); Assert.Contains("042917", m.Html); Assert.Contains("042917", m.Text); Assert.Contains("10 minutes", m.Text);
    }
    [Fact] public void Shop_names_and_devices_are_html_encoded()
    {
        var m = EmailTemplates.RequestReceived("a@b.co", "<b>Evil</b> & Co", "MB-2026-ABC234", "iPhone <script>", null);
        Assert.False(m.Html.Contains("<b>Evil</b>")); Assert.False(m.Html.Contains("<script>")); Assert.Contains("&lt;script&gt;", m.Html);
    }
    [Fact] public void The_request_email_has_the_reference_and_only_has_a_link_when_one_is_known()
    {
        Assert.Contains("MB-2026-ABC234", EmailTemplates.RequestReceived("a@b.co", "S", "MB-2026-ABC234", "d", null).Text);
        Assert.False(EmailTemplates.RequestReceived("a@b.co", "S", "MB-2026-ABC234", "d", null).Html.Contains("href"));
        Assert.Contains("https://x.test/track?reference=MB-2026-ABC234", EmailTemplates.RequestReceived("a@b.co", "S", "MB-2026-ABC234", "d", "https://x.test/track?reference=MB-2026-ABC234").Html);
    }
    [Fact] public void The_bill_email_has_the_number_amount_and_link()
    {
        var m = EmailTemplates.Bill("a@b.co", "S", "MB/2026-27/00001", 15000m, "iPhone 13", "https://x.test/bill/tok");
        Assert.Contains("MB/2026-27/00001", m.Subject); Assert.Contains("15000.00", m.Text); Assert.Contains("https://x.test/bill/tok", m.Html);
    }
}

public class EmailOptionsTests
{
    [Fact] public void Not_configured_without_user_and_password() { Assert.False(new EmailOptions().IsConfigured); Assert.False(new EmailOptions { User = "a@gmail.com" }.IsConfigured); Assert.True(new EmailOptions { User = "a@gmail.com", Password = "x" }.IsConfigured); }
    [Fact] public void A_local_test_mailbox_needs_no_password_but_only_without_encryption()
    {
        Assert.True(new EmailOptions { Host = "localhost", Port = 2525, UseSsl = false }.IsConfigured);
        Assert.False(new EmailOptions { Host = "localhost", Port = 2525, UseSsl = true }.IsConfigured);       // Gmail-style needs the app password
        Assert.False(new EmailOptions { Host = "", UseSsl = false }.IsConfigured);
    }
    [Fact] public void The_test_email_has_a_subject_and_text() { var m = EmailTemplates.Test("a@b.co", "Shop"); Assert.Contains("Test email", m.Subject); Assert.Contains("sending works", m.Text); }
    [Fact] public void Links_use_the_public_address_without_a_double_slash()
    {
        Assert.Null(new EmailOptions().Link("/bill/x"));
        Assert.Equal("https://shop.test/bill/x", new EmailOptions { PublicBaseUrl = "https://shop.test/" }.Link("/bill/x"));
    }
}
