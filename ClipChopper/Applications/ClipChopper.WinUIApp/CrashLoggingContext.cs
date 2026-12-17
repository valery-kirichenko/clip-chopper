using System;
using System.Threading;
using Microsoft.UI.Dispatching;

namespace ClipChopper.WinUIApp
{
    internal sealed class CrashLoggingContext : DispatcherQueueSynchronizationContext
    {
        private readonly CrashLog _log;

        public CrashLoggingContext(DispatcherQueue queue, CrashLog log)
            : base(queue)
        {
            _log = log;
        }

        public override void Post(SendOrPostCallback callback, object? state)
        {
            // Async event failures can leave the dispatcher without reaching either unhandled exception event.
            base.Post(Invoke, state);

            void Invoke(object? value)
            {
                try
                {
                    callback(value);
                }
                catch (Exception error)
                {
                    _log.Write(error);
                    throw;
                }
            }
        }
    }
}
