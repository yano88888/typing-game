using System;
using System.Collections.Generic;
using System.Text;

internal sealed class RomajiMatcher
{
    // Each choice describes one spelling and the possible spellings that can follow it.
    private sealed class Choice
    {
        public readonly string Keys;
        public readonly Choice[] Next;

        public Choice(string keys, Choice[] next)
        {
            Keys = keys;
            Next = next;
        }
    }

    private readonly struct Cursor
    {
        public readonly Choice Choice;
        public readonly int Offset;

        public Cursor(Choice choice, int offset)
        {
            Choice = choice;
            Offset = offset;
        }
    }

    private List<Cursor> cursors = new List<Cursor>();
    private List<Cursor> matches = new List<Cursor>();

    public string Display { get; private set; }
    public int Position { get; private set; }
    public bool IsComplete => cursors.Count == 0;

    public RomajiMatcher(string furigana, IReadOnlyDictionary<string, List<string>> dictionary)
    {
        string reading = Normalize(furigana);
        var suffixes = new Choice[reading.Length + 1][];
        suffixes[reading.Length] = Array.Empty<Choice>();

        for (int i = reading.Length - 1; i >= 0; i--)
        {
            char kana = reading[i];
            Choice[] next = suffixes[i + 1];
            var choices = new List<Choice>();

            if (i + 1 < reading.Length && dictionary.TryGetValue(reading.Substring(i, 2), out var pair))
            {
                AddSpellings(choices, pair, suffixes[i + 2]);
            }

            if (kana == 'っ')
            {
                AddDoubledConsonants(choices, next);
            }

            if (kana == 'ん')
            {
                AddNSpellings(choices, next);
            }
            else if (dictionary.TryGetValue(kana.ToString(), out var single) && !IsIgnored(kana))
            {
                AddSpellings(choices, single, next);
            }
            else if (IsLiteral(kana))
            {
                choices.Add(new Choice(char.ToLowerInvariant(kana).ToString(), next));
            }

            suffixes[i] = choices.Count == 0 ? next : choices.ToArray();
        }

        AddCursors(cursors, suffixes[0]);
        Display = PreferredSuffix();
    }

    public bool TryAccept(char key)
    {
        key = char.ToLowerInvariant(key);
        matches.Clear();

        foreach (Cursor cursor in cursors)
        {
            Choice choice = cursor.Choice;
            if (choice.Keys[cursor.Offset] != key)
            {
                continue;
            }

            int nextOffset = cursor.Offset + 1;
            if (nextOffset < choice.Keys.Length)
            {
                matches.Add(new Cursor(choice, nextOffset));
            }
            else if (choice.Next.Length == 0)
            {
                Display = Display.Substring(0, Position) + key;
                Position++;
                cursors.Clear();
                return true;
            }
            else
            {
                AddCursors(matches, choice.Next);
            }
        }

        if (matches.Count == 0)
        {
            return false;
        }

        var previous = cursors;
        cursors = matches;
        matches = previous;
        Display = Display.Substring(0, Position) + key + PreferredSuffix();
        Position++;
        return true;
    }

    private string PreferredSuffix()
    {
        if (cursors.Count == 0)
        {
            return string.Empty;
        }

        var suffix = new StringBuilder();
        Cursor cursor = cursors[0];
        suffix.Append(cursor.Choice.Keys, cursor.Offset, cursor.Choice.Keys.Length - cursor.Offset);
        for (Choice[] next = cursor.Choice.Next; next.Length > 0; next = next[0].Next)
        {
            suffix.Append(next[0].Keys);
        }
        return suffix.ToString();
    }

    private static void AddCursors(List<Cursor> list, Choice[] choices)
    {
        foreach (Choice choice in choices)
        {
            list.Add(new Cursor(choice, 0));
        }
    }

    private static void AddSpellings(List<Choice> choices, List<string> spellings, Choice[] next)
    {
        foreach (string spelling in spellings)
        {
            choices.Add(new Choice(spelling, next));
        }
    }

    private static void AddDoubledConsonants(List<Choice> choices, Choice[] next)
    {
        var used = new HashSet<char>();
        foreach (Choice following in next)
        {
            char consonant = following.Keys[0];
            if (consonant >= 'a' && consonant <= 'z' && "aiueon".IndexOf(consonant) < 0 && used.Add(consonant))
            {
                choices.Add(new Choice(consonant.ToString(), Array.FindAll(next, choice => choice.Keys[0] == consonant)));
            }
        }
    }

    private static void AddNSpellings(List<Choice> choices, Choice[] next)
    {
        Choice[] shortN = Array.FindAll(next, choice => !NeedsDoubleN(choice));
        var doubleN = new Choice("nn", next);
        if (next.Length == 0 || NeedsDoubleN(next[0]))
        {
            choices.Add(doubleN);
        }
        if (shortN.Length > 0)
        {
            choices.Add(new Choice("n", shortN));
        }
        if (next.Length > 0 && !NeedsDoubleN(next[0]))
        {
            choices.Add(doubleN);
        }
    }

    private static bool NeedsDoubleN(Choice following) => "aiueoyn".IndexOf(following.Keys[0]) >= 0;

    public static char? FindUnsupportedCharacter(string furigana, IReadOnlyDictionary<string, List<string>> dictionary)
    {
        string reading = Normalize(furigana);
        for (int i = 0; i < reading.Length; i++)
        {
            char kana = reading[i];
            if (i + 1 < reading.Length && dictionary.ContainsKey(reading.Substring(i, 2)))
            {
                i++;
            }
            else if (!IsIgnored(kana) && !IsLiteral(kana) && !dictionary.ContainsKey(kana.ToString()))
            {
                return kana;
            }
        }
        return null;
    }

    private static bool IsIgnored(char kana) => char.IsWhiteSpace(kana) || kana == '、' || kana == '。';

    private static bool IsLiteral(char key)
    {
        char lowered = char.ToLowerInvariant(key);
        return (lowered >= 'a' && lowered <= 'z') || (key >= '0' && key <= '9') || "!?-~[]'".IndexOf(key) >= 0;
    }

    private static string Normalize(string furigana)
    {
        char[] normalized = furigana.Normalize(NormalizationForm.FormKC).ToCharArray();
        for (int i = 0; i < normalized.Length; i++)
        {
            if (normalized[i] >= 'ァ' && normalized[i] <= 'ヶ')
            {
                normalized[i] = (char)(normalized[i] - ('ァ' - 'ぁ'));
            }
        }
        return new string(normalized);
    }
}
