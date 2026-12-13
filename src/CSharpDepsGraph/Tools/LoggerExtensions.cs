using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace CSharpDepsGraph.Tools;

/// <summary>
/// Extension for <see cref="ILogger"/>
/// </summary>
public static class LoggerExtensions
{
    /// <summary>
    /// Beginning scope with finalization message on dispose
    /// </summary>
    public static IDisposable BeginProcessScope(
        this ILogger logger
        )
    {
        return new ProcessFinalizer(logger, null, null);
    }

    /// <summary>
    /// Beginning scope(with scope vars) with finalization message on dispose
    /// </summary>
    public static IDisposable BeginProcessScope(
        this ILogger logger,
        string messageFormat,
        params object?[] args
        )
    {
        var scope = logger.BeginScope(messageFormat, args);

        return new ProcessFinalizer(logger, scope, null);
    }

    internal class ProcessFinalizer : IDisposable
    {
        private readonly Stopwatch _sw;
        private readonly ILogger _logger;
        private readonly IDisposable? _scope;
        private readonly string _endMessage;

        public ProcessFinalizer(
            ILogger logger,
            IDisposable? scope,
            string? endMessage
            )
        {
            _logger = logger;
            _scope = scope;
            _endMessage = endMessage ?? "Complete";

            _sw = new Stopwatch();
            _sw.Start();
        }

        public void Dispose()
        {
            _sw.Stop();
            _logger.LogInformation($"{_endMessage}({_sw.Elapsed})");

            _scope?.Dispose();
        }
    }
}