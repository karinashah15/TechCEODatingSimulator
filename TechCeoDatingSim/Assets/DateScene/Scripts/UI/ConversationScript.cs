using System;
using System.Collections.Generic;
using UnityEngine;

namespace TechCeoDatingSim.DateScene.UI
{
    public enum ChatOutcome
    {
        Neutral,
        Good,
        Bad,
    }

    /// <summary>One question the player can ask, her answer, and how it lands.</summary>
    [Serializable]
    public class ChatChoice
    {
        [Tooltip("What you say (shown on the button and then as your message).")]
        [TextArea(1, 3)] public string text;
        [Tooltip("Her response.")]
        [TextArea(1, 4)] public string reply;
        public ChatOutcome outcome;
        [Tooltip("Anger points this adds (negative calms her). See Conversation Script > Anger Per Point.")]
        public int anger;
        [Tooltip("Index of the objective this leads to, or -1 to end the conversation.")]
        public int next = -1;
    }

    /// <summary>One objective of the date: an opening line, then the questions you can ask.</summary>
    [Serializable]
    public class ChatNode
    {
        [Tooltip("Shown as a caption in the thread, e.g. \"Objective 2: Her childhood\".")]
        public string title;
        [Tooltip("Who says the opening line.")]
        public ChatSpeaker openerSpeaker = ChatSpeaker.You;
        [TextArea(1, 4)] public string opener;
        public List<ChatChoice> choices = new List<ChatChoice>();
    }

    /// <summary>
    /// A character's whole date conversation: who she is, and the objectives in order.
    /// Node 0 is where it starts; each choice's <see cref="ChatChoice.next"/> says where it goes.
    /// </summary>
    [CreateAssetMenu(menuName = "Tech CEO Dating Sim/Conversation Script", fileName = "Conversation")]
    public class ConversationScript : ScriptableObject
    {
        [Header("Character")]
        public string characterName = "Emily";
        [Tooltip("Her secret identity. Not shown to the player.")]
        public string identity;
        [Tooltip("Who she claims to be.")]
        [TextArea(1, 2)] public string coverIdentity;
        [TextArea(1, 3)] public string personality;
        [Tooltip("What the player is trying to find out (for the writers; not shown in game yet).")]
        [TextArea(1, 3)] public string goal;

        [Header("Anger")]
        [Tooltip("How much of the anger bar one anger point fills (0.1 = ten points fills it).")]
        [Range(0.01f, 1f)] public float angerPerPoint = 0.1f;

        [Header("Objectives")]
        public List<ChatNode> nodes = new List<ChatNode>();

        [Header("Reactions")]
        [Tooltip("Things she might say when you break something. One is picked at random each time.")]
        public List<string> breakReactions = new List<string>();
        [Tooltip("Things she says (in a speech bubble) when you hit her with something. One is picked at random each time.")]
        public List<string> hitReactions = new List<string>
        {
            "Ow! Did you just throw that at me?!",
            "Hey! Watch it!",
            "Are you serious right now?",
            "Stop throwing things at me!",
            "That actually hurt!",
            "What is wrong with you?!",
        };

        [Header("Ending")]
        [Tooltip("What she says after the last objective, before she gets up to go to the bathroom. Leave empty to say nothing.")]
        [TextArea(1, 3)] public string exitLine = "Excuse me, I'm just going to use the bathroom. I'll be right back!";
    }
}
