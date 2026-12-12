using System;
using UnityEditor;
using UnityEngine;

namespace NeonArcade.Editor
{
    [InitializeOnLoad]
    internal sealed class VisualStudioMessagingWarningFilter : ILogHandler
    {
        const string Prefix = "Unable to use UDP port ";
        const string Suffix = " for VS/Unity messaging. You should check if another process is already bound to this port or if your firewall settings are compatible.";
        readonly ILogHandler previous;

        static VisualStudioMessagingWarningFilter()
        {
            var logger = Debug.unityLogger;
            var filter = new VisualStudioMessagingWarningFilter(logger.logHandler);
            logger.logHandler = filter;
            AssemblyReloadEvents.beforeAssemblyReload += () =>
            {
                if (logger.logHandler == filter) logger.logHandler = filter.previous;
            };
        }

        VisualStudioMessagingWarningFilter(ILogHandler previous) => this.previous = previous;

        public void LogFormat(LogType type, UnityEngine.Object context, string format, params object[] args)
        {
            if (type == LogType.Warning && format == "{0}" && args.Length == 1 && args[0] is string message &&
                message.StartsWith(Prefix, StringComparison.Ordinal) && message.EndsWith(Suffix, StringComparison.Ordinal) &&
                ushort.TryParse(message.Substring(Prefix.Length, message.Length - Prefix.Length - Suffix.Length), out _))
                return;
            previous.LogFormat(type, context, format, args);
        }

        public void LogException(Exception exception, UnityEngine.Object context) => previous.LogException(exception, context);
    }
}
