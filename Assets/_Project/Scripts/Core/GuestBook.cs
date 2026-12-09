using System;
using System.Text;

namespace DeckArpg.Core
{
    /// <summary>
    /// The Lobby's guest book (docs/design/story.md, docs/specs/m5.7-front-end.md): The House keeps a tally mark for
    /// each of Nico's attempts, and the defeat screen shows it. One mark per defeat, saved between sessions through
    /// <see cref="RetroSettings.Store"/>, the one installed settings store.
    /// </summary>
    public static class GuestBook
    {
        public const string AttemptsKey = "progress.guestbook.attempts";
        /// <summary>One full group of five tally marks: four strokes and a crossing one (ASCII, so every UI font has it).</summary>
        public const string FullGroup = "||||/";

        /// <summary>Marks so far (never negative).</summary>
        public static int Attempts => Math.Max(0, RetroSettings.Store.GetInt(AttemptsKey, 0));

        /// <summary>Adds one mark and saves it.</summary>
        public static void AddAttempt()
        {
            var store = RetroSettings.Store;
            int next = Attempts == int.MaxValue ? int.MaxValue : Attempts + 1;
            store.SetInt(AttemptsKey, next);
            store.Save();
        }

        /// <summary>
        /// The marks as drawn on the defeat screen: <see cref="FullGroup"/> per five, space-separated, then the
        /// leftover strokes (7 -> "||||/ ||"). Empty for 0 or less.
        /// </summary>
        public static string Tally(int marks)
        {
            if (marks <= 0) return string.Empty;
            var text = new StringBuilder();
            for (int i = 0; i < marks / 5; i++)
            {
                if (text.Length > 0) text.Append(' ');
                text.Append(FullGroup);
            }
            if (marks % 5 > 0)
            {
                if (text.Length > 0) text.Append(' ');
                text.Append('|', marks % 5);
            }
            return text.ToString();
        }
    }
}
