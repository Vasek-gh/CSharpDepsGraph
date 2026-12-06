namespace CSharpDepsGraph.Building.Services;

public class Metrics2
{
    /*public static IDisposable BeginProcessScope()
    {

    }

    internal class Scope : IDisposable
    {
        private readonly IDisposable? _scope;
        private readonly string _endMessage;

        public Scope(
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
    }*/
}