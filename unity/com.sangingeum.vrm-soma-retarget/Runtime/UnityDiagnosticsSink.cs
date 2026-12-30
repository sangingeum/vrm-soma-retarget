using System;
using UnityEngine;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Retarget;

namespace VrmSomaRetarget.Unity
{
    /// <summary>
    /// Unity logging sink helpers for <see cref="RuntimeDiagnosticsCollector"/>.
    /// Routes library <see cref="Diagnostic"/> entries to Unity's <see cref="Debug"/> console
    /// according to <see cref="DiagnosticSeverity"/> while keeping the core collector engine-agnostic.
    /// </summary>
    public static class UnityDiagnosticsSink
    {
        /// <summary>Default console message prefix used by <see cref="LogToUnityConsole"/>.</summary>
        public const string DefaultTag = "[VrmSomaRetarget]";

        /// <summary>
        /// Creates a <see cref="RuntimeDiagnosticsCollector"/> whose <see cref="RuntimeDiagnosticsCollector.Sink"/>
        /// logs accepted diagnostics to Unity's <see cref="Debug"/> console.
        /// </summary>
        public static RuntimeDiagnosticsCollector CreateUnityLogCollector(
            DiagnosticSeverity minimumSeverity = DiagnosticSeverity.Warning,
            bool recordEntries = true,
            string tag = DefaultTag)
        {
            var prefix = string.IsNullOrEmpty(tag) ? DefaultTag : tag;
            return new RuntimeDiagnosticsCollector(
                minimumSeverity,
                diagnostic => LogToUnityConsole(diagnostic, prefix),
                recordEntries);
        }

        /// <summary>
        /// Logs a single library <see cref="Diagnostic"/> to Unity's console using
        /// <see cref="Debug.Log(object)"/>, <see cref="Debug.LogWarning(object)"/>, or
        /// <see cref="Debug.LogError(object)"/> based on <see cref="Diagnostic.Severity"/>.
        /// </summary>
        public static void LogToUnityConsole(Diagnostic diagnostic, string tag = DefaultTag)
        {
            var prefix = string.IsNullOrEmpty(tag) ? DefaultTag : tag;
            var text = prefix + " " + diagnostic.ToString();
            switch (diagnostic.Severity)
            {
                case DiagnosticSeverity.Error:
                    Debug.LogError(text);
                    break;
                case DiagnosticSeverity.Warning:
                    Debug.LogWarning(text);
                    break;
                default:
                    Debug.Log(text);
                    break;
            }
        }
    }
}
