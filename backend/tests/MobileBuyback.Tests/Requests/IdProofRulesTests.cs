using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Quotes;
using Xunit;

namespace MobileBuyback.Tests.Requests;

public class IdProofRulesTests
{
    private static readonly string[] Types = { "Aadhaar", "Driving licence", "Voter ID", "PAN", "Passport", "Other" };
    private static string ValidAadhaar(string first11) => first11 + IdProofRules.VerhoeffCheckDigit(first11);
    private static InspectionRequirementsDto Req(bool photos = true, int min = 2, bool type = true, bool number = true, bool idPhoto = true) =>
        new(photos, min, 8, type, number, idPhoto, 2, Types, true, null, 24);

    // ---------- Verhoeff ----------
    [Fact] public void The_published_Verhoeff_example_is_valid() { Assert.Equal(3, IdProofRules.VerhoeffCheckDigit("236")); Assert.True(IdProofRules.VerhoeffValid("2363")); }
    [Fact] public void A_changed_digit_or_a_swap_is_caught()
    {
        Assert.False(IdProofRules.VerhoeffValid("2364"));
        Assert.False(IdProofRules.VerhoeffValid("2633"));     // two digits swapped
        Assert.False(IdProofRules.VerhoeffValid(""));
        Assert.False(IdProofRules.VerhoeffValid("23a3"));
    }
    [Fact] public void Every_generated_number_validates()
    {
        for (var i = 0; i < 200; i++) Assert.True(IdProofRules.VerhoeffValid("2" + (1234567 + i * 7919).ToString("D10") + IdProofRules.VerhoeffCheckDigit("2" + (1234567 + i * 7919).ToString("D10"))));
    }

    // ---------- numbers by type ----------
    [Fact] public void A_valid_Aadhaar_passes_with_or_without_spaces()
    {
        var n = ValidAadhaar("23456789012");
        Assert.Null(IdProofRules.NumberProblem("Aadhaar", n));
        Assert.Null(IdProofRules.NumberProblem("Aadhaar", $"{n[..4]} {n[4..8]} {n[8..]}"));
    }
    [Fact] public void A_bad_Aadhaar_is_refused()
    {
        var n = ValidAadhaar("23456789012");
        Assert.NotNull(IdProofRules.NumberProblem("Aadhaar", n[..11]));                       // 11 digits
        Assert.NotNull(IdProofRules.NumberProblem("Aadhaar", n[..11] + ((n[11] - '0' + 1) % 10)));   // wrong check digit
        Assert.NotNull(IdProofRules.NumberProblem("Aadhaar", ValidAadhaar("12345678901")));   // cannot start with 0 or 1
        Assert.NotNull(IdProofRules.NumberProblem("Aadhaar", "ABCD EFGH IJKL"));
    }
    [Theory]
    [InlineData("PAN", "ABCDE1234F", true)] [InlineData("PAN", "abcde1234f", true)] [InlineData("PAN", "ABCDE12345", false)] [InlineData("PAN", "ABCD1234F", false)]
    [InlineData("Voter ID", "ABC1234567", true)] [InlineData("Voter ID", "AB12345678", false)]
    [InlineData("Passport", "A1234567", true)] [InlineData("Passport", "12345678", false)]
    [InlineData("Driving licence", "UP14 20110012345", true)] [InlineData("Driving licence", "UP14", false)]
    [InlineData("Other", "REF-2024/889", true)] [InlineData("Other", "ab", false)] [InlineData("Other", "<script>", false)]
    public void Numbers_must_look_right_for_their_type(string type, string number, bool ok) => Assert.Equal(ok, IdProofRules.NumberProblem(type, number) is null);

    // ---------- storing ----------
    [Fact] public void An_Aadhaar_number_is_never_stored_in_full()
    {
        var n = ValidAadhaar("23456789012");
        var stored = IdProofRules.Store("Aadhaar", $"{n[..4]} {n[4..8]} {n[8..]}");
        Assert.Equal("XXXX XXXX " + n[8..], stored);
        Assert.False(stored.Contains(n[..8]));
    }
    [Fact] public void Other_numbers_are_stored_upper_case_with_single_spaces() => Assert.Equal("UP14 20110012345", IdProofRules.Store("Driving licence", "  up14   20110012345 "));
    [Fact] public void Both_the_Aadhaar_spelling_variants_are_recognised() { Assert.True(IdProofRules.IsAadhaar("Aadhaar")); Assert.True(IdProofRules.IsAadhaar("Aadhar card")); Assert.False(IdProofRules.IsAadhaar("PAN")); }

    // ---------- what the agent typed ----------
    [Fact] public void Nothing_typed_clears_the_record() => Assert.Empty(IdProofRules.ValidateIdentity("", "", Types));
    [Fact] public void A_number_needs_a_type() => Assert.Single(IdProofRules.ValidateIdentity("", "ABCDE1234F", Types));
    [Fact] public void A_type_alone_is_accepted() => Assert.Empty(IdProofRules.ValidateIdentity("PAN", "", Types));
    [Fact] public void A_type_the_shop_does_not_accept_is_refused() => Assert.Single(IdProofRules.ValidateIdentity("Library card", "12345678", Types));
    [Fact] public void The_type_check_ignores_upper_and_lower_case() => Assert.Empty(IdProofRules.ValidateIdentity("pan", "ABCDE1234F", Types));
    [Fact] public void A_wrong_number_for_the_type_is_refused() => Assert.Single(IdProofRules.ValidateIdentity("PAN", "12345", Types));

    // ---------- what is still missing ----------
    [Fact] public void With_everything_required_and_nothing_done_four_things_are_missing() => Assert.Equal(4, IdProofRules.MissingEvidence(Req(), 0, 0, null, null).Count);
    [Fact] public void Photos_count_against_the_minimum()
    {
        Assert.Single(IdProofRules.MissingEvidence(Req(min: 3), 2, 1, "PAN", "ABCDE1234F"));
        Assert.Empty(IdProofRules.MissingEvidence(Req(min: 3), 3, 1, "PAN", "ABCDE1234F"));
    }
    [Fact] public void Anything_the_owner_switched_off_is_not_asked_for() => Assert.Empty(IdProofRules.MissingEvidence(Req(photos: false, type: false, number: false, idPhoto: false), 0, 0, null, null));
    [Fact] public void Only_the_ID_photo_can_be_required_on_its_own() => Assert.Equal(new[] { "ID proof: add a photo of the ID." }, IdProofRules.MissingEvidence(Req(photos: false, type: false, number: false), 0, 0, null, null));
    [Fact] public void Required_photos_ask_for_at_least_one_even_if_the_minimum_is_zero() => Assert.Single(IdProofRules.MissingEvidence(Req(min: 0, type: false, number: false, idPhoto: false), 0, 0, null, null));

    // ---------- the owner's settings ----------
    private static SaveInspectionSettingsRequest Settings() => new() { PhonePhotosRequired = true, MinPhonePhotos = 2, MaxPhonePhotos = 8, IdTypeRequired = true, IdNumberRequired = true, IdPhotoRequired = true, MaxIdPhotos = 2, IdTypes = Types.ToList() };
    [Fact] public void The_default_settings_are_valid() => Assert.Empty(IdProofRules.ValidateSettings(Settings()));
    [Fact] public void The_agent_offer_limit_must_be_a_sensible_amount_or_empty()
    {
        var s = Settings(); s.AgentMaxOffer = null; Assert.Empty(IdProofRules.ValidateSettings(s));
        s.AgentMaxOffer = 25000; Assert.Empty(IdProofRules.ValidateSettings(s));
        s.AgentMaxOffer = -1; Assert.NotEmpty(IdProofRules.ValidateSettings(s));
        s.AgentMaxOffer = 20_000_000; Assert.NotEmpty(IdProofRules.ValidateSettings(s));
    }
    [Fact] public void The_agent_reopen_time_is_between_zero_and_thirty_days()
    {
        var s = Settings(); s.AgentReopenHours = 0; Assert.Empty(IdProofRules.ValidateSettings(s));
        s.AgentReopenHours = 720; Assert.Empty(IdProofRules.ValidateSettings(s));
        s.AgentReopenHours = 721; Assert.NotEmpty(IdProofRules.ValidateSettings(s));
        s.AgentReopenHours = -1; Assert.NotEmpty(IdProofRules.ValidateSettings(s));
    }
    [Fact] public void The_minimum_cannot_exceed_the_maximum() { var s = Settings(); s.MinPhonePhotos = 9; Assert.NotEmpty(IdProofRules.ValidateSettings(s)); }
    [Fact] public void Required_photos_need_a_minimum_of_one() { var s = Settings(); s.MinPhonePhotos = 0; Assert.NotEmpty(IdProofRules.ValidateSettings(s)); }
    [Fact] public void An_ID_number_needs_the_ID_type() { var s = Settings(); s.IdTypeRequired = false; Assert.Single(IdProofRules.ValidateSettings(s)); }
    [Fact] public void There_must_be_at_least_one_distinct_id_type_with_a_sensible_name()
    {
        var s = Settings(); s.IdTypes = new(); Assert.NotEmpty(IdProofRules.ValidateSettings(s));
        s.IdTypes = new() { "PAN", "pan" }; Assert.NotEmpty(IdProofRules.ValidateSettings(s));
        s.IdTypes = new() { "A|B" }; Assert.NotEmpty(IdProofRules.ValidateSettings(s));
        s.IdTypes = new() { "X" }; Assert.NotEmpty(IdProofRules.ValidateSettings(s));
    }
    [Fact] public void Types_are_stored_and_read_back_in_order_without_duplicates()
    {
        Assert.Equal("Aadhaar|PAN", IdProofRules.JoinTypes(new[] { " Aadhaar ", "", "PAN" }));
        Assert.Equal(new[] { "Aadhaar", "PAN" }, IdProofRules.ParseTypes("Aadhaar| PAN |aadhaar|"));
    }
}
