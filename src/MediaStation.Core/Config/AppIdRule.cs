using System.Text.RegularExpressions;

namespace MediaStation.Core.Config;

/// <summary>
/// Jedna reguła kebab-case dla <c>id</c> i <c>service</c> w <c>apps.json</c> oraz <c>appId</c> z CLI (F2): ta sama
/// wartość dostaje ten sam werdykt w obu drogach.
/// </summary>
public static class AppIdRule
{
    // \z, nie $: w .NET `$` pasuje też przed końcowym \n, więc „netflix\n” przeszedłby jako poprawny.
    private static readonly Regex KebabCase = new(@"^[a-z][a-z0-9]*(-[a-z0-9]+)*\z", RegexOptions.CultureInvariant);

    public static bool IsValid(string value) => KebabCase.IsMatch(value);
}
