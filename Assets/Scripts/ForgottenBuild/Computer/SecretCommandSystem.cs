using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace ForgottenBuild
{
    /// <summary>
    /// Local, story-only terminal command handler. Connect a UI input field to SubmitCommand
    /// and display onOutput messages in a text panel. It does not execute shell or system commands.
    /// </summary>
    public sealed class SecretCommandSystem : MonoBehaviour
    {
        [Serializable]
        private class TerminalRecord
        {
            public string command;
            [TextArea(2, 6)] public string response;
            [Range(0, 5)] public int requiredChapter;
        }

        [Header("Terminal content")]
        [SerializeField] private string welcomeMessage = "GILLA ARCHIVE TERMINAL // TYPE HELP";
        [SerializeField] private TerminalRecord[] records =
        {
            new TerminalRecord { command = "help", response = "AVAILABLE: HELP, STATUS, LOG_01, LOG_02, SIGNAL", requiredChapter = 0 },
            new TerminalRecord { command = "status", response = "BUILD STATUS: UNSTABLE\nARCHIVE INTEGRITY: 71%\nUNRECOGNIZED PRESENCE: DETECTED", requiredChapter = 0 },
            new TerminalRecord { command = "log_01", response = "RECOVERED NOTE:\nThe test room was empty when we left. The camera disagrees.", requiredChapter = 1 },
            new TerminalRecord { command = "log_02", response = "RECOVERED NOTE:\nDo not follow the figure when it appears beyond the glass.", requiredChapter = 3 },
            new TerminalRecord { command = "signal", response = "SIGNAL TRACE: 00-00-00\nSOURCE: LOCAL\nRESPONSE: ...WE SEE YOU...", requiredChapter = 2 }
        };

        [Header("Output")]
        [SerializeField] private UnityEvent<string> onOutput = new UnityEvent<string>();

        private readonly HashSet<string> unlockedCommands = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private void Start()
        {
            onOutput?.Invoke(welcomeMessage);
        }

        /// <summary>Call this from the terminal UI's submit button or input field.</summary>
        public void SubmitCommand(string rawCommand)
        {
            string command = (rawCommand ?? string.Empty).Trim();
            if (command.Length == 0) return;

            TerminalRecord match = FindRecord(command);
            if (match == null)
            {
                onOutput?.Invoke("UNKNOWN COMMAND: " + command.ToUpperInvariant());
                return;
            }

            int chapter = ARGDirector.Instance != null ? ARGDirector.Instance.CurrentChapter : 0;
            if (chapter < match.requiredChapter)
            {
                onOutput?.Invoke("ACCESS DENIED // ARCHIVE NODE LOCKED");
                return;
            }

            unlockedCommands.Add(match.command);
            onOutput?.Invoke(match.response);
        }

        public void PrintWelcome()
        {
            onOutput?.Invoke(welcomeMessage);
        }

        public bool IsCommandUnlocked(string command)
        {
            return unlockedCommands.Contains(command ?? string.Empty);
        }

        private TerminalRecord FindRecord(string command)
        {
            if (records == null) return null;
            for (int i = 0; i < records.Length; i++)
            {
                if (records[i] != null && string.Equals(records[i].command, command, StringComparison.OrdinalIgnoreCase))
                    return records[i];
            }
            return null;
        }
    }
}