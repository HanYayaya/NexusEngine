using System;

namespace NexusEngine.Resource
{
    internal sealed class YooAssetLogger : YooAsset.ILogger
    {
        public void Log(string message) => NexusEngine.Log.Info(message);

        public void LogWarning(string message) => NexusEngine.Log.Warning(message);

        public void LogError(string message) => NexusEngine.Log.Error(message);

        public void LogException(Exception exception) => NexusEngine.Log.Exception(exception);
    }
}
