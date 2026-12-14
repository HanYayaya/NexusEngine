using UnityEngine;

namespace NexusEngine
{
    public sealed class UnityLogWriter : ILogWriter
    {
        public void Write(in LogEntry entry)
        {
            if (entry.Exception != null)
            {
                Debug.LogException(entry.Exception, entry.Context);
                return;
            }

            switch (entry.Level)
            {
                case LogLevel.Info:
                    Debug.Log(entry.Message, entry.Context);
                    break;
                case LogLevel.Warning:
                    Debug.LogWarning(entry.Message, entry.Context);
                    break;
                case LogLevel.Error:
                    Debug.LogError(entry.Message, entry.Context);
                    break;
            }
        }
    }
}
