using FluentValidation;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Identity.Login;

/// <summary>The code as people type it, the same at every door.</summary>
internal static class LoginCodeRules
{
    public static IRuleBuilderOptions<T, string?> MustBeLoginCode<T>(this IRuleBuilder<T, string?> rule) =>
        rule.NotEmpty()
            .Must(code => code is not null && Normalize(code) is { Length: 6 } digits && Digits.AreAllLatin(digits))
            .WithErrorCode("validation.invalid_format");

    /// <summary>The code may be typed with Persian digits or pasted with spaces.</summary>
    public static string Normalize(string code) => Digits.ToLatin(code).Trim();
}
