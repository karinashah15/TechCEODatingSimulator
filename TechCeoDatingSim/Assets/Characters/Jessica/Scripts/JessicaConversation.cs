using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace TechCeoDatingSim.Jessica
{
    public enum JessicaEndReason
    {
        None,              // still going (or not started)
        Completed,         // all objectives done
        AngerLimitReached  // anger >= limit: she is upset and the date goes badly
    }

    public enum JessicaLineKind { Opening, Question, Answer }

    /// <summary>A line as it is spoken during the conversation, with context for the UI.</summary>
    public sealed class JessicaSpokenLine
    {
        public JessicaSpokenLine(JessicaLine line, JessicaLineKind kind, int objectiveIndex, string optionId)
        {
            LineId = line.lineId;
            Speaker = line.speaker;
            Text = line.text;
            Kind = kind;
            ObjectiveIndex = objectiveIndex;
            OptionId = optionId;
        }

        public string LineId { get; private set; }
        public string Speaker { get; private set; }   // "Jessica" or "Guy"
        public string Text { get; private set; }
        public JessicaLineKind Kind { get; private set; }
        public int ObjectiveIndex { get; private set; } // 0-based
        public string OptionId { get; private set; }  // null for opening lines
        public bool IsPlayer { get { return Speaker == JessicaLine.SpeakerGuy; } }

        public override string ToString() { return Speaker + ": " + Text; }
    }

    public sealed class JessicaConversationSummary
    {
        public JessicaConversationSummary(int good, int neutral, int bad, int finalAnger,
            JessicaEndReason endReason, bool suspicionFlagged, int questionsAnswered)
        {
            GoodCount = good;
            NeutralCount = neutral;
            BadCount = bad;
            FinalAnger = finalAnger;
            EndReason = endReason;
            SuspicionFlagged = suspicionFlagged;
            QuestionsAnswered = questionsAnswered;
        }

        public int GoodCount { get; private set; }
        public int NeutralCount { get; private set; }
        public int BadCount { get; private set; }
        public int FinalAnger { get; private set; }
        public JessicaEndReason EndReason { get; private set; }
        /// <summary>Did the conversation reveal anything suspicious? Always false for Jessica.</summary>
        public bool SuspicionFlagged { get; private set; }
        public int QuestionsAnswered { get; private set; }

        public override string ToString()
        {
            return "End: " + EndReason + " | Good " + GoodCount + ", Neutral " + NeutralCount + ", Bad " + BadCount
                + " | Anger " + FinalAnger + " | Suspicion flagged: " + SuspicionFlagged;
        }
    }

    /// <summary>
    /// Jessica's date conversation, as plain C# (not a MonoBehaviour).
    /// Flow per objective: ObjectiveChanged, LineSpoken(opening), OptionsPresented.
    /// Then Choose(id): LineSpoken(question), LineSpoken(answer), AngerChanged (if it changed),
    /// then the next objective or Ended.
    /// </summary>
    public sealed class JessicaConversation
    {
        public const int DefaultAngerLimit = 6;

        private static readonly IReadOnlyList<JessicaOption> NoOptions =
            new ReadOnlyCollection<JessicaOption>(new JessicaOption[0]);

        public event Action<JessicaSpokenLine> LineSpoken;
        public event Action<IReadOnlyList<JessicaOption>> OptionsPresented;
        public event Action<int> AngerChanged;
        public event Action<int, string> ObjectiveChanged; // (0-based index, title)
        public event Action<JessicaEndReason> Ended;

        private readonly JessicaCharacterData _data;
        private readonly Random _random;
        private IReadOnlyList<JessicaOption> _currentOptions = NoOptions;
        private bool _awaitingChoice;
        private int _good;
        private int _neutral;
        private int _bad;
        private int _answered;

        /// <param name="data">Data from JessicaDataLoader.</param>
        /// <param name="angerLimit">Anger at which the date ends badly (placeholder 6 = three BAD answers).</param>
        /// <param name="shuffleOptions">Shuffle the 4 options of each objective (off = authored A-D order).</param>
        /// <param name="random">Optional seeded Random for repeatable shuffles.</param>
        public JessicaConversation(JessicaCharacterData data, int angerLimit = DefaultAngerLimit,
            bool shuffleOptions = false, Random random = null)
        {
            if (data == null) throw new ArgumentNullException("data");
            if (angerLimit < 1) throw new ArgumentOutOfRangeException("angerLimit", angerLimit, "angerLimit must be at least 1.");

            List<string> errors = JessicaDataLoader.Validate(data);
            if (errors.Count > 0)
                throw new JessicaDataException("Jessica's data is invalid:\n- " + string.Join("\n- ", errors.ToArray()));

            _data = data;
            _random = random ?? new Random();
            AngerLimit = angerLimit;
            ShuffleOptions = shuffleOptions;
            CurrentObjectiveIndex = -1;
        }

        public JessicaCharacterData Data { get { return _data; } }
        public int AngerLimit { get; private set; }
        public bool ShuffleOptions { get; private set; }
        public int Anger { get; private set; }
        public int ObjectiveCount { get { return _data.objectives.Count; } }
        public int CurrentObjectiveIndex { get; private set; } // -1 before Begin()
        public bool HasBegun { get; private set; }
        public JessicaEndReason EndReason { get; private set; }
        public bool IsEnded { get { return EndReason != JessicaEndReason.None; } }
        /// <summary>True while the options are on screen and Choose() may be called.</summary>
        public bool IsAwaitingChoice { get { return _awaitingChoice; } }

        public JessicaObjective CurrentObjective
        {
            get
            {
                int i = CurrentObjectiveIndex;
                return i >= 0 && i < _data.objectives.Count ? _data.objectives[i] : null;
            }
        }

        /// <summary>The options the player can pick right now (empty when not awaiting a choice).</summary>
        public IReadOnlyList<JessicaOption> CurrentOptions { get { return _currentOptions; } }

        /// <summary>Starts objective 1. Can only be called once per conversation.</summary>
        public void Begin()
        {
            if (HasBegun)
                throw new InvalidOperationException("JessicaConversation.Begin() was already called. Create a new JessicaConversation to play again.");
            HasBegun = true;
            StartObjective(0);
        }

        /// <summary>Picks an option ("A".."D") for the current objective.</summary>
        public void Choose(string optionId)
        {
            if (!HasBegun)
                throw new InvalidOperationException("Call Begin() before Choose().");
            if (IsEnded)
                throw new InvalidOperationException("The conversation has already ended (" + EndReason + "). Choose() can't be called any more.");
            if (!_awaitingChoice)
                throw new InvalidOperationException("Choose() was called while lines were still being spoken. Wait for OptionsPresented.");

            JessicaOption option = null;
            foreach (JessicaOption candidate in _currentOptions)
            {
                if (candidate.id == optionId)
                {
                    option = candidate;
                    break;
                }
            }
            if (option == null)
            {
                List<string> valid = new List<string>();
                foreach (JessicaOption candidate in _currentOptions) valid.Add(candidate.id);
                throw new ArgumentException("Unknown option id \"" + optionId + "\" for objective \"" + CurrentObjective.id
                    + "\". Valid ids: " + string.Join(", ", valid.ToArray()) + ".", "optionId");
            }

            int index = CurrentObjectiveIndex;
            _awaitingChoice = false;
            _currentOptions = NoOptions;
            _answered++;
            switch (option.Outcome)
            {
                case JessicaOutcome.Good: _good++; break;
                case JessicaOutcome.Neutral: _neutral++; break;
                case JessicaOutcome.Bad: _bad++; break;
            }

            Speak(option.question, JessicaLineKind.Question, index, option.id);
            Speak(option.answer, JessicaLineKind.Answer, index, option.id);
            ApplyAnger(option.angerDelta);

            // If the last answer also hits the limit, AngerLimitReached wins over Completed.
            if (Anger >= AngerLimit) End(JessicaEndReason.AngerLimitReached);
            else if (index + 1 >= _data.objectives.Count) End(JessicaEndReason.Completed);
            else StartObjective(index + 1);
        }

        public JessicaConversationSummary GetSummary()
        {
            // Nothing Jessica says is suspicious, so SuspicionFlagged is always false.
            return new JessicaConversationSummary(_good, _neutral, _bad, Anger, EndReason, false, _answered);
        }

        private void StartObjective(int index)
        {
            CurrentObjectiveIndex = index;
            JessicaObjective objective = _data.objectives[index];

            Action<int, string> objectiveChanged = ObjectiveChanged;
            if (objectiveChanged != null) objectiveChanged(index, objective.title);

            Speak(objective.opening, JessicaLineKind.Opening, index, null);

            List<JessicaOption> options = new List<JessicaOption>(objective.options);
            if (ShuffleOptions)
            {
                for (int i = options.Count - 1; i > 0; i--)
                {
                    int j = _random.Next(i + 1);
                    JessicaOption swap = options[i];
                    options[i] = options[j];
                    options[j] = swap;
                }
            }
            _currentOptions = options.AsReadOnly();
            _awaitingChoice = true;

            // Nothing runs after this, so a listener may safely call Choose() from inside it.
            Action<IReadOnlyList<JessicaOption>> optionsPresented = OptionsPresented;
            if (optionsPresented != null) optionsPresented(_currentOptions);
        }

        private void Speak(JessicaLine line, JessicaLineKind kind, int objectiveIndex, string optionId)
        {
            Action<JessicaSpokenLine> lineSpoken = LineSpoken;
            if (lineSpoken != null) lineSpoken(new JessicaSpokenLine(line, kind, objectiveIndex, optionId));
        }

        private void ApplyAnger(int delta)
        {
            int newAnger = Math.Max(0, Anger + delta); // anger never goes below 0
            if (newAnger == Anger) return;
            Anger = newAnger;
            Action<int> angerChanged = AngerChanged;
            if (angerChanged != null) angerChanged(Anger);
        }

        private void End(JessicaEndReason reason)
        {
            EndReason = reason;
            Action<JessicaEndReason> ended = Ended;
            if (ended != null) ended(reason);
        }
    }
}
