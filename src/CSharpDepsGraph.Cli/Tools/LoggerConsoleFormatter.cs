using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System.Runtime.InteropServices;

namespace CSharpDepsGraph.Cli.Tools;

public class LoggerConsoleFormatter : Microsoft.Extensions.Logging.Console.ConsoleFormatter
{
    public static readonly string Id = nameof(LoggerConsoleFormatter);

    private static readonly bool _isColorSupported = IsColorSupported();
    private static readonly string _defaultForegroundColor = "\e[39m\e[22m";
    private static readonly string _defaultBackgroundColor = "\e[49m";

    public LoggerConsoleFormatter()
        : base(Id)
    {
    }

    public override void Write<TState>(in LogEntry<TState> logEntry, IExternalScopeProvider? scopeProvider, TextWriter textWriter)
    {
        var message = logEntry.Formatter(logEntry.State, logEntry.Exception);
        if (logEntry.Exception == null && message == null)
        {
            return;
        }

        WriteLevel(textWriter, logEntry.LogLevel);
        WriteCategory(textWriter, logEntry.Category);
        WriteScope(textWriter, scopeProvider);
        WriteMessage(textWriter, message, logEntry.Exception?.ToString());
        textWriter.WriteLine();
    }

    private static void WriteLevel(TextWriter textWriter, LogLevel logLevel)
    {
        var levelStr = logLevel switch
        {
            LogLevel.Trace => "trce",
            LogLevel.Debug => "dbug",
            LogLevel.Information => "info",
            LogLevel.Warning => "warn",
            LogLevel.Error => "fail",
            LogLevel.Critical => "crit",
            _ => throw new ArgumentOutOfRangeException(nameof(logLevel))
        };

        (ConsoleColor? foreground, ConsoleColor? background) c = logLevel switch
        {
            LogLevel.Trace => (ConsoleColor.Gray, ConsoleColor.Black),
            LogLevel.Debug => (ConsoleColor.Gray, ConsoleColor.Black),
            LogLevel.Information => (ConsoleColor.DarkGreen, ConsoleColor.Black),
            LogLevel.Warning => (ConsoleColor.Yellow, ConsoleColor.Black),
            LogLevel.Error => (ConsoleColor.Black, ConsoleColor.DarkRed),
            LogLevel.Critical => (ConsoleColor.White, ConsoleColor.DarkRed),
            _ => (null, null)
        };

        WriteColoredString(textWriter, levelStr, c.background, c.foreground);

        textWriter.Write(": ");
    }

    private static void WriteCategory(TextWriter textWriter, string category)
    {
        const string baseName = nameof(CSharpDepsGraph);

        var categorySpan = category.AsSpan();
        if (category.StartsWith(baseName, StringComparison.InvariantCulture) && category.Length > baseName.Length + 1)
        {
            categorySpan = categorySpan.Slice(baseName.Length + 1);
        }

        textWriter.Write(categorySpan);
    }

    private static void WriteMessage(TextWriter textWriter, string? message, string? exception)
    {
        if (message is not null)
        {
            textWriter.Write(" ");
            textWriter.Write(message);
        }

        if (exception is not null)
        {
            textWriter.Write(" ");
            textWriter.Write(exception);
        }
    }

    private static void WriteScope(TextWriter textWriter, IExternalScopeProvider? scopeProvider)
    {
        if (scopeProvider is null)
        {
            return;
        }

        var hasValues = false;

        scopeProvider.ForEachScope((scope, state) =>
        {
            if (!hasValues)
            {
                textWriter.Write("[");
                hasValues = true;
            }

            state.Write(scope?.ToString());
        }, textWriter);

        if (hasValues)
        {
            textWriter.Write("]");
        }
    }

    private static void WriteColoredString(TextWriter textWriter, string message, ConsoleColor? background, ConsoleColor? foreground)
    {
        if (!_isColorSupported)
        {
            textWriter.Write(message);
            return;
        }

        if (background.HasValue)
        {
            textWriter.Write(GetBackgroundColorEscapeCode(background.Value));
        }

        if (foreground.HasValue)
        {
            textWriter.Write(GetForegroundColorEscapeCode(foreground.Value));
        }

        textWriter.Write(message);

        if (foreground.HasValue)
        {
            textWriter.Write(_defaultForegroundColor);
        }

        if (background.HasValue)
        {
            textWriter.Write(_defaultBackgroundColor);
        }
    }

    private static string GetForegroundColorEscapeCode(ConsoleColor color)
    {
        return color switch
        {
            ConsoleColor.Black => "\e[30m",
            ConsoleColor.DarkRed => "\e[31m",
            ConsoleColor.DarkGreen => "\e[32m",
            ConsoleColor.DarkYellow => "\e[33m",
            ConsoleColor.DarkBlue => "\e[34m",
            ConsoleColor.DarkMagenta => "\e[35m",
            ConsoleColor.DarkCyan => "\e[36m",
            ConsoleColor.Gray => "\e[37m",
            ConsoleColor.Red => "\e[1m\e[31m",
            ConsoleColor.Green => "\e[1m\e[32m",
            ConsoleColor.Yellow => "\e[1m\e[33m",
            ConsoleColor.Blue => "\e[1m\e[34m",
            ConsoleColor.Magenta => "\e[1m\e[35m",
            ConsoleColor.Cyan => "\e[1m\e[36m",
            ConsoleColor.White => "\e[1m\e[37m",
            _ => ""
        };
    }

    private static string GetBackgroundColorEscapeCode(ConsoleColor color)
    {
        return color switch
        {
            ConsoleColor.Black => "\e[40m",
            ConsoleColor.DarkRed => "\e[41m",
            ConsoleColor.DarkGreen => "\e[42m",
            ConsoleColor.DarkYellow => "\e[43m",
            ConsoleColor.DarkBlue => "\e[44m",
            ConsoleColor.DarkMagenta => "\e[45m",
            ConsoleColor.DarkCyan => "\e[46m",
            ConsoleColor.Gray => "\e[47m",
            _ => ""
        };
    }

    private static bool IsColorSupported()
    {
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NO_COLOR")))
        {
            return false;
        }

        if (Console.IsOutputRedirected)
        {
            return false;
        }

        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            var term = Environment.GetEnvironmentVariable("TERM");
            if (string.IsNullOrEmpty(term) || string.Equals(term, "dumb", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }
}