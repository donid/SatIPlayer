using System.Text;

namespace SatIpRecordingScheduler.Services;

/// <summary>
/// Builds a file name that is safe on Linux and Windows from a recording title.
/// </summary>
public static class FileNameSanitizer
{
    private const string cFallbackName = "recording";
    private static readonly char[] cInvalidChars = ['/', '\\', ':', '*', '?', '"', '<', '>', '|', '\'', '`', '$', '&', ';'];

    public static string Sanitize(string? title, string extension)
    {
        StringBuilder builder = new();
        bool lastWasSeparator = false;
        foreach (char character in (title ?? string.Empty).Trim())
        {
            bool isSeparator = char.IsWhiteSpace(character) || char.IsControl(character) || Array.IndexOf(cInvalidChars, character) >= 0;
            if (isSeparator)
            {
                if (!lastWasSeparator && builder.Length > 0)
                {
                    builder.Append('_');
                }

                lastWasSeparator = true;
            }
            else
            {
                builder.Append(character);
                lastWasSeparator = false;
            }
        }

        string name = builder.ToString().Trim('_', '.', '-');
        if (name.Length == 0)
        {
            name = cFallbackName;
        }

        return name + NormalizeExtension(extension);
    }

    private static string NormalizeExtension(string? extension)
    {
        string trimmed = (extension ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return string.Empty;
        }

        return trimmed.StartsWith('.') ? trimmed : "." + trimmed;
    }
}
