using System;
using Object = UnityEngine.Object;

namespace NexusEngine
{
    public readonly struct LogEntry
    {
        public LogLevel Level { get; }

        public string Message { get; }

        public Exception Exception { get; }

        public Object Context { get; }

        public DateTime Timestamp { get; }

        internal LogEntry(LogLevel level, string message, Exception exception, Object context)
        {
            Level = level;
            Message = message;
            Exception = exception;
            Context = context;
            Timestamp = DateTime.Now;
        }
    }
}
