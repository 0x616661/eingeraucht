using System.Text;

namespace Eingeraucht.Cli;

internal static class ConsoleInput
{
    public static string ReadSecret(string prompt)
    {
        if (Console.IsInputRedirected) return Console.ReadLine() ?? "";

        Console.Write(prompt);
        var sb = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) break;
            if (key.Key == ConsoleKey.Backspace)
            {
                if (sb.Length > 0) sb.Length--;
            }
            else if (!char.IsControl(key.KeyChar))
            {
                sb.Append(key.KeyChar);
            }
        }
        Console.WriteLine();
        return sb.ToString();
    }

    public static bool Confirm(string question)
    {
        Console.Write($"{question} [j/N] ");
        var answer = Console.ReadLine()?.Trim().ToLowerInvariant();
        return answer is "j" or "ja" or "y" or "yes";
    }
}
