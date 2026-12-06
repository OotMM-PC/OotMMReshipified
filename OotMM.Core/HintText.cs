using System.Net;
using System.Text;

namespace OotMM.Core;

public static class HintText
{
    private static readonly IReadOnlyDictionary<char, string> Colors = new Dictionary<char, string>
    {
        ['r'] = "#EB6657",
        ['g'] = "#8CD980",
        ['b'] = "#7FA6EB",
        ['c'] = "#7FD8E6",
        ['p'] = "#C7A6F2",
        ['y'] = "#F2D27C",
    };

    private static string? ColorOf(char code, Game stoneGame) =>
        code == 'o' ? stoneGame == Game.Mm ? "#F0A050" : Colors['y'] : Colors.GetValueOrDefault(code);

    public static string Plain(string text)
    {
        var plain = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '%' && i + 1 < text.Length)
            {
                i++;
                continue;
            }

            plain.Append(text[i]);
        }

        return plain.ToString();
    }

    public static string Rich(string text, Game stoneGame)
    {
        var rich = new StringBuilder(text.Length * 2);
        var open = false;
        var run = new StringBuilder();
        void Flush()
        {
            rich.Append(WebUtility.HtmlEncode(run.ToString()));
            run.Clear();
        }

        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] != '%' || i + 1 >= text.Length)
            {
                run.Append(text[i]);
                continue;
            }

            Flush();
            if (open)
            {
                rich.Append("</span>");
                open = false;
            }

            if (ColorOf(text[++i], stoneGame) is { } color)
            {
                rich.Append($"<span style=\"color:{color}\">");
                open = true;
            }
        }

        Flush();
        if (open)
        {
            rich.Append("</span>");
        }

        return rich.ToString();
    }
}
