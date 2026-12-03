namespace MobileBuyback.Api.Auth;

public static class PasswordPolicy
{
    public const int MinLength = 10;

    public static List<string> Validate(string? password)
    {
        var errors = new List<string>();
        if (string.IsNullOrEmpty(password) || password.Length < MinLength)
            errors.Add($"Password must be at least {MinLength} characters.");
        if (password is { Length: > 100 }) errors.Add("Password must be at most 100 characters.");
        if (password is not null && !password.Any(char.IsLetter)) errors.Add("Password must contain at least one letter.");
        if (password is not null && !password.Any(char.IsDigit)) errors.Add("Password must contain at least one number.");
        return errors;
    }
}
