using System;
using System.Collections.Generic;
using System.Globalization;
using Object = UnityEngine.Object;

namespace NexusEngine
{
    public static class Log
    {
        private static readonly List<ILogWriter> s_Writers = new List<ILogWriter>();

        public static LogLevel MinimumLevel { get; set; } = LogLevel.Info;

        public static void AddWriter(ILogWriter writer)
        {
            if (writer == null) return;

            s_Writers.Add(writer);
        }

        /// <summary>清空已注册的 Writer，保留当前最低日志等级。</summary>
        public static void Clear() => s_Writers.Clear();

        public static bool IsEnabled(LogLevel level) => level >= MinimumLevel;

        // 上下文放在消息之前，避免 Unity 对象作为格式参数时与上下文重载冲突。
        public static void Info(string message) => Write(LogLevel.Info, message);

        public static void Info(Object context, string message) => Write(LogLevel.Info, message, null, context);

        public static void Info<T1>(string format, T1 arg1) => WriteFormat(LogLevel.Info, null, format, arg1);

        public static void Info<T1>(Object context, string format, T1 arg1) => WriteFormat(LogLevel.Info, context, format, arg1);

        public static void Info<T1, T2>(string format, T1 arg1, T2 arg2) => WriteFormat(LogLevel.Info, null, format, arg1, arg2);

        public static void Info<T1, T2>(Object context, string format, T1 arg1, T2 arg2) => WriteFormat(LogLevel.Info, context, format, arg1, arg2);

        public static void Info<T1, T2, T3>(string format, T1 arg1, T2 arg2, T3 arg3) => WriteFormat(LogLevel.Info, null, format, arg1, arg2, arg3);

        public static void Info<T1, T2, T3>(Object context, string format, T1 arg1, T2 arg2, T3 arg3) => WriteFormat(LogLevel.Info, context, format, arg1, arg2, arg3);

        public static void Info<T1, T2, T3, T4>(string format, T1 arg1, T2 arg2, T3 arg3, T4 arg4) => WriteFormat(LogLevel.Info, null, format, arg1, arg2, arg3, arg4);

        public static void Info<T1, T2, T3, T4>(Object context, string format, T1 arg1, T2 arg2, T3 arg3, T4 arg4) => WriteFormat(LogLevel.Info, context, format, arg1, arg2, arg3, arg4);

        public static void Warning(string message) => Write(LogLevel.Warning, message);

        public static void Warning(Object context, string message) => Write(LogLevel.Warning, message, null, context);

        public static void Warning<T1>(string format, T1 arg1) => WriteFormat(LogLevel.Warning, null, format, arg1);

        public static void Warning<T1>(Object context, string format, T1 arg1) => WriteFormat(LogLevel.Warning, context, format, arg1);

        public static void Warning<T1, T2>(string format, T1 arg1, T2 arg2) => WriteFormat(LogLevel.Warning, null, format, arg1, arg2);

        public static void Warning<T1, T2>(Object context, string format, T1 arg1, T2 arg2) => WriteFormat(LogLevel.Warning, context, format, arg1, arg2);

        public static void Warning<T1, T2, T3>(string format, T1 arg1, T2 arg2, T3 arg3) => WriteFormat(LogLevel.Warning, null, format, arg1, arg2, arg3);

        public static void Warning<T1, T2, T3>(Object context, string format, T1 arg1, T2 arg2, T3 arg3) => WriteFormat(LogLevel.Warning, context, format, arg1, arg2, arg3);

        public static void Warning<T1, T2, T3, T4>(string format, T1 arg1, T2 arg2, T3 arg3, T4 arg4) => WriteFormat(LogLevel.Warning, null, format, arg1, arg2, arg3, arg4);

        public static void Warning<T1, T2, T3, T4>(Object context, string format, T1 arg1, T2 arg2, T3 arg3, T4 arg4) => WriteFormat(LogLevel.Warning, context, format, arg1, arg2, arg3, arg4);

        public static void Error(string message) => Write(LogLevel.Error, message);

        public static void Error(Object context, string message) => Write(LogLevel.Error, message, null, context);

        public static void Error<T1>(string format, T1 arg1) => WriteFormat(LogLevel.Error, null, format, arg1);

        public static void Error<T1>(Object context, string format, T1 arg1) => WriteFormat(LogLevel.Error, context, format, arg1);

        public static void Error<T1, T2>(string format, T1 arg1, T2 arg2) => WriteFormat(LogLevel.Error, null, format, arg1, arg2);

        public static void Error<T1, T2>(Object context, string format, T1 arg1, T2 arg2) => WriteFormat(LogLevel.Error, context, format, arg1, arg2);

        public static void Error<T1, T2, T3>(string format, T1 arg1, T2 arg2, T3 arg3) => WriteFormat(LogLevel.Error, null, format, arg1, arg2, arg3);

        public static void Error<T1, T2, T3>(Object context, string format, T1 arg1, T2 arg2, T3 arg3) => WriteFormat(LogLevel.Error, context, format, arg1, arg2, arg3);

        public static void Error<T1, T2, T3, T4>(string format, T1 arg1, T2 arg2, T3 arg3, T4 arg4) => WriteFormat(LogLevel.Error, null, format, arg1, arg2, arg3, arg4);

        public static void Error<T1, T2, T3, T4>(Object context, string format, T1 arg1, T2 arg2, T3 arg3, T4 arg4) => WriteFormat(LogLevel.Error, context, format, arg1, arg2, arg3, arg4);

        public static void Exception(Exception exception) => Exception(exception, null);

        public static void Exception(Exception exception, Object context)
        {
            if (exception == null) throw new ArgumentNullException(nameof(exception));
            Write(LogLevel.Error, exception.Message, exception, context);
        }

        private static void WriteFormat<T1>(LogLevel level, Object context, string format, T1 arg1)
        {
            if (!CanWrite(level)) return;
            Dispatch(new LogEntry(level, string.Format(CultureInfo.InvariantCulture, format, arg1), null, context));
        }

        private static void WriteFormat<T1, T2>(LogLevel level, Object context, string format, T1 arg1, T2 arg2)
        {
            if (!CanWrite(level)) return;
            Dispatch(new LogEntry(level, string.Format(CultureInfo.InvariantCulture, format, arg1, arg2), null, context));
        }

        private static void WriteFormat<T1, T2, T3>(LogLevel level, Object context, string format, T1 arg1, T2 arg2, T3 arg3)
        {
            if (!CanWrite(level)) return;
            Dispatch(new LogEntry(level, string.Format(CultureInfo.InvariantCulture, format, arg1, arg2, arg3), null, context));
        }

        private static void WriteFormat<T1, T2, T3, T4>(LogLevel level, Object context, string format, T1 arg1, T2 arg2, T3 arg3, T4 arg4)
        {
            if (!CanWrite(level)) return;
            Dispatch(new LogEntry(level, string.Format(CultureInfo.InvariantCulture, format, arg1, arg2, arg3, arg4), null, context));
        }

        private static void Write(LogLevel level, string message, Exception exception = null, Object context = null)
        {
            if (!CanWrite(level)) return;
            Dispatch(new LogEntry(level, message, exception, context));
        }

        private static void Dispatch(in LogEntry entry)
        {
            for (var i = 0; i < s_Writers.Count; i++)
            {
                s_Writers[i].Write(in entry);
            }
        }

        private static bool CanWrite(LogLevel level) => s_Writers.Count > 0 && IsEnabled(level);
    }
}
