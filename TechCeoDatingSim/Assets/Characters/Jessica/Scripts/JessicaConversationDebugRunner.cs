using System;
using System.Collections.Generic;
using UnityEngine;

namespace TechCeoDatingSim.Jessica
{
    /// <summary>
    /// TESTING ONLY. Attach to an empty GameObject and press Play to click through Jessica's
    /// conversation with simple OnGUI buttons (no real UI, no Input class needed).
    /// The buttons show in the Editor's Game view, not inside a VR headset.
    /// </summary>
    [AddComponentMenu("Tech CEO Dating Sim/Jessica/Jessica Conversation Debug Runner")]
    public class JessicaConversationDebugRunner : MonoBehaviour
    {
        [Tooltip("Anger at which Jessica is upset and the date ends. Placeholder, tune with the team.")]
        [Min(1)] public int angerLimit = JessicaConversation.DefaultAngerLimit;

        [Tooltip("Shuffle the four options for each objective.")]
        public bool shuffleOptions = false;

        [Tooltip("Show GOOD / NEUTRAL / BAD next to each option (handy for testing).")]
        public bool showOutcomes = true;

        [Tooltip("Also print every line and event to the Console.")]
        public bool logToConsole = true;

        private const string LogPrefix = "[Jessica] ";

        private JessicaConversation _conversation;
        private JessicaEvidence _evidence;
        private readonly List<string> _transcript = new List<string>();
        private string _objectiveLabel = "";
        private string _error;
        private Vector2 _scroll;
        private GUIStyle _labelStyle;
        private GUIStyle _buttonStyle;

        // Clicks are applied in Update(), not inside OnGUI(), so the GUI layout never changes mid-frame.
        private string _pendingChoice;
        private bool _pendingRestart;
        private bool _pendingLogEvidence;

        private void Start()
        {
            StartNewConversation();
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void Update()
        {
            if (_pendingRestart)
            {
                _pendingRestart = false;
                _pendingChoice = null;
                StartNewConversation();
            }
            if (_pendingChoice != null)
            {
                string choice = _pendingChoice;
                _pendingChoice = null;
                try
                {
                    _conversation.Choose(choice);
                }
                catch (Exception e)
                {
                    _error = e.Message;
                    Debug.LogException(e, this);
                }
            }
            if (_pendingLogEvidence)
            {
                _pendingLogEvidence = false;
                LogEvidence();
            }
        }

        /// <summary>Loads the JSON and starts a fresh conversation.</summary>
        public void StartNewConversation()
        {
            Unsubscribe();
            _conversation = null;
            _evidence = null;
            _transcript.Clear();
            _objectiveLabel = "";
            _error = null;

            JessicaCharacterData data;
            try
            {
                data = JessicaDataLoader.LoadFromResources();
                _evidence = new JessicaEvidence(data);
                _conversation = new JessicaConversation(data, Mathf.Max(1, angerLimit), shuffleOptions);
            }
            catch (Exception e)
            {
                _error = e.Message;
                Debug.LogError(LogPrefix + e.Message, this);
                return;
            }

            _conversation.LineSpoken += HandleLineSpoken;
            _conversation.OptionsPresented += HandleOptionsPresented;
            _conversation.AngerChanged += HandleAngerChanged;
            _conversation.ObjectiveChanged += HandleObjectiveChanged;
            _conversation.Ended += HandleEnded;
            _conversation.Begin();
        }

        private void Unsubscribe()
        {
            if (_conversation == null) return;
            _conversation.LineSpoken -= HandleLineSpoken;
            _conversation.OptionsPresented -= HandleOptionsPresented;
            _conversation.AngerChanged -= HandleAngerChanged;
            _conversation.ObjectiveChanged -= HandleObjectiveChanged;
            _conversation.Ended -= HandleEnded;
        }

        private void HandleLineSpoken(JessicaSpokenLine line)
        {
            AddEntry(line.Speaker + ": " + line.Text, line.LineId);
        }

        private void HandleOptionsPresented(IReadOnlyList<JessicaOption> options)
        {
            if (!logToConsole) return;
            List<string> ids = new List<string>();
            foreach (JessicaOption option in options) ids.Add(option.id);
            Debug.Log(LogPrefix + "Options: " + string.Join(", ", ids.ToArray()), this);
        }

        private void HandleAngerChanged(int anger)
        {
            AddEntry("(Anger is now " + anger + " / " + _conversation.AngerLimit + ")", null);
        }

        private void HandleObjectiveChanged(int index, string title)
        {
            _objectiveLabel = (index + 1) + " / " + _conversation.ObjectiveCount + ": " + title;
            AddEntry("--- " + _objectiveLabel + " ---", null);
        }

        private void HandleEnded(JessicaEndReason reason)
        {
            AddEntry("=== " + _conversation.GetSummary() + " ===", null);
        }

        private void AddEntry(string entry, string lineId)
        {
            _transcript.Add(entry);
            _scroll.y = float.MaxValue; // keep the newest line in view
            if (logToConsole) Debug.Log(LogPrefix + (lineId != null ? lineId + " | " : "") + entry, this);
        }

        private void LogEvidence()
        {
            if (_evidence == null) return;
            Debug.Log(LogPrefix + "Purse (top to bottom), sign: " + _evidence.PurseHasSign, this);
            foreach (JessicaPurseItem item in _evidence.PurseItemsByDepth)
            {
                string link = !string.IsNullOrEmpty(item.clearedBy) ? " (cleared by " + item.clearedBy + ")"
                    : !string.IsNullOrEmpty(item.clears) ? " (clears " + item.clears + ")" : "";
                if (item.explainedBy != null && item.explainedBy.Count > 0)
                    link += " (explained by " + string.Join(", ", item.explainedBy.ToArray()) + ")";
                Debug.Log(LogPrefix + "  depth " + item.depth + ": " + item.label + " [" + item.verdict + "]" + link, this);
            }
            foreach (JessicaPhoneThread t in _evidence.PhoneThreads)
            {
                string last = t.messages.Count > 0 ? t.messages[t.messages.Count - 1].text : "";
                Debug.Log(LogPrefix + "  phone thread " + t.contact + " (" + t.time + "): " + last + " [" + t.category + "]"
                    + (t.redHerring ? " RED HERRING: " + t.innocentExplanation : ""), this);
            }
            foreach (JessicaPhoneEmail e in _evidence.PhoneEmails)
            {
                Debug.Log(LogPrefix + "  phone email " + e.from + ": " + e.subject + " [" + e.category + "]"
                    + (e.redHerring ? " RED HERRING: " + e.innocentExplanation : ""), this);
            }
            foreach (JessicaPhonePhoto p in _evidence.PhonePhotos)
            {
                Debug.Log(LogPrefix + "  phone photo: " + p.caption + " [" + p.category + "]", this);
            }
        }

        private void OnGUI()
        {
            if (_labelStyle == null)
            {
                _labelStyle = new GUIStyle(GUI.skin.label);
                _labelStyle.wordWrap = true;
                _buttonStyle = new GUIStyle(GUI.skin.button);
                _buttonStyle.wordWrap = true;
                _buttonStyle.alignment = TextAnchor.MiddleLeft;
            }

            float width = Mathf.Min(640f, Screen.width - 20f);
            GUILayout.BeginArea(new Rect(10f, 10f, width, Screen.height - 20f), GUI.skin.box);
            GUILayout.Label("Jessica conversation debug runner (testing only)");

            if (_error != null)
            {
                GUILayout.Label("Error: " + _error, _labelStyle);
            }

            if (_conversation != null)
            {
                GUILayout.Label("Objective " + _objectiveLabel);
                GUILayout.Label("Anger: " + _conversation.Anger + " / " + _conversation.AngerLimit);

                _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));
                foreach (string entry in _transcript) GUILayout.Label(entry, _labelStyle);
                GUILayout.EndScrollView();

                if (_conversation.IsAwaitingChoice)
                {
                    foreach (JessicaOption option in _conversation.CurrentOptions)
                    {
                        string label = option.id + ") " + option.question.text;
                        if (showOutcomes)
                            label += "   [" + option.outcome + ", anger " + (option.angerDelta > 0 ? "+" : "") + option.angerDelta + "]";
                        if (GUILayout.Button(label, _buttonStyle)) _pendingChoice = option.id;
                    }
                }
                else if (_conversation.IsEnded)
                {
                    GUILayout.Label(_conversation.EndReason == JessicaEndReason.Completed
                        ? "Date finished. (Correct final call for Jessica: go on a second date.)"
                        : "Jessica is upset. The date went badly.", _labelStyle);
                }
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Restart")) _pendingRestart = true;
            if (_evidence != null && GUILayout.Button("Log purse + phone to Console")) _pendingLogEvidence = true;
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }
    }
}
