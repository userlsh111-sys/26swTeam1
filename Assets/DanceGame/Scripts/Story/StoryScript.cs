using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

// Story script data model + parser. Pure C# (no Unity calls) so it is easy to test.
// Script syntax is documented in Assets/DanceGame/Story/README.md.

public enum StoryCommandType
{
    Line, Background, Show, Hide, HideAll, Move, Expression,
    Fade, Wait, Title, HideBox, Choice, Label, Goto, End
}

public enum StagePosition { Left, Center, Right }

[Serializable]
public class StoryChoice
{
    public string text;
    public string translation;
    public string target;
}

public class StoryCommand
{
    public StoryCommandType type;
    public int lineNumber;

    // Line
    public string speaker;      // null = narration
    public string expression;   // optional, e.g. "excited"
    public string text;
    public string translation;

    // Stage commands
    public string id;           // character / background / label id
    public StagePosition position = StagePosition.Center;
    public bool hasPosition;
    public float seconds = -1f; // -1 = use the director's default
    public bool fadeOut;        // @fade out
    public bool throughBlack;   // @bg <id> fade
    public bool instant;        // @bg <id> cut

    public List<StoryChoice> choices;
}

public static class StoryScriptParser
{
    private static readonly Regex SpeakerLine =
        new Regex(@"^([A-Za-z_][A-Za-z0-9_]*)\s*(?:\(\s*([^)]*?)\s*\))?\s*:\s*(.*)$");

    public static List<StoryCommand> Parse(string source, List<string> warnings)
    {
        var commands = new List<StoryCommand>();
        if (string.IsNullOrEmpty(source)) return commands;
        string[] lines = source.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        StoryCommand lastChoice = null;

        for (int i = 0; i < lines.Length; i++)
        {
            int lineNo = i + 1;
            string line = lines[i].Trim().TrimStart('﻿');
            if (line.Length == 0 || line.StartsWith("#") || line.StartsWith("//")) continue;

            if (line.StartsWith("-"))
            {
                if (lastChoice == null) { Warn(warnings, lineNo, "Choice option without @choice."); continue; }
                lastChoice.choices.Add(ParseChoice(line.Substring(1).Trim(), lineNo, warnings));
                continue;
            }
            lastChoice = null;

            if (line.StartsWith("@"))
            {
                StoryCommand cmd = ParseCommand(line.Substring(1).Trim(), lineNo, warnings);
                if (cmd == null) continue;
                commands.Add(cmd);
                if (cmd.type == StoryCommandType.Choice) lastChoice = cmd;
                continue;
            }

            commands.Add(ParseLine(line, lineNo));
        }

        Validate(commands, warnings);
        return commands;
    }

    // ---------- dialogue ----------

    private static StoryCommand ParseLine(string line, int lineNo)
    {
        var cmd = new StoryCommand { type = StoryCommandType.Line, lineNumber = lineNo };
        string content = line;
        Match m = SpeakerLine.Match(line);
        if (m.Success)
        {
            string speaker = m.Groups[1].Value.ToLowerInvariant();
            cmd.speaker = speaker == "narration" || speaker == "narrator" ? null : speaker;
            cmd.expression = m.Groups[2].Success && m.Groups[2].Value.Length > 0 ? m.Groups[2].Value.ToLowerInvariant() : null;
            content = m.Groups[3].Value;
        }
        SplitTranslation(content, out cmd.text, out cmd.translation);
        return cmd;
    }

    private static StoryChoice ParseChoice(string body, int lineNo, List<string> warnings)
    {
        var choice = new StoryChoice();
        int arrow = body.LastIndexOf("->", StringComparison.Ordinal);
        if (arrow < 0) Warn(warnings, lineNo, "Choice option needs '-> label'.");
        else
        {
            choice.target = body.Substring(arrow + 2).Trim();
            body = body.Substring(0, arrow).Trim();
        }
        SplitTranslation(body, out choice.text, out choice.translation);
        return choice;
    }

    private static void SplitTranslation(string content, out string text, out string translation)
    {
        int bar = content.IndexOf('|');
        text = Unescape((bar < 0 ? content : content.Substring(0, bar)).Trim());
        translation = bar < 0 ? null : Unescape(content.Substring(bar + 1).Trim());
        if (translation != null && translation.Length == 0) translation = null;
    }

    private static string Unescape(string s) { return s.Replace("\\n", "\n"); }

    // ---------- @commands ----------

    private static StoryCommand ParseCommand(string body, int lineNo, List<string> warnings)
    {
        string[] t = body.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        if (t.Length == 0) { Warn(warnings, lineNo, "Empty command."); return null; }
        string name = t[0].ToLowerInvariant();
        var cmd = new StoryCommand { lineNumber = lineNo };

        switch (name)
        {
            case "bg":
            case "background":
                if (!Need(t, 2, lineNo, warnings, "@bg <id> [fade|cut|cross] [seconds]")) return null;
                cmd.type = StoryCommandType.Background;
                cmd.id = t[1].ToLowerInvariant();
                for (int i = 2; i < t.Length; i++)
                {
                    string a = t[i].ToLowerInvariant();
                    if (a == "fade") cmd.throughBlack = true;
                    else if (a == "cut") cmd.instant = true;
                    else if (a == "cross") { }
                    else if (!TryFloat(a, out cmd.seconds)) Warn(warnings, lineNo, "Unknown @bg option '" + t[i] + "'.");
                }
                return cmd;

            case "show":
                if (!Need(t, 2, lineNo, warnings, "@show <character> [left|center|right] [expression]")) return null;
                cmd.type = StoryCommandType.Show;
                cmd.id = t[1].ToLowerInvariant();
                for (int i = 2; i < t.Length; i++)
                {
                    // Use a local: a failed TryPosition must not overwrite an already parsed position.
                    if (TryPosition(t[i], out StagePosition parsed)) { cmd.position = parsed; cmd.hasPosition = true; }
                    else cmd.expression = t[i].ToLowerInvariant();
                }
                return cmd;

            case "hide":
                if (!Need(t, 2, lineNo, warnings, "@hide <character>")) return null;
                cmd.type = StoryCommandType.Hide;
                cmd.id = t[1].ToLowerInvariant();
                return cmd;

            case "hideall":
                cmd.type = StoryCommandType.HideAll;
                return cmd;

            case "move":
                if (!Need(t, 3, lineNo, warnings, "@move <character> <left|center|right>")) return null;
                cmd.type = StoryCommandType.Move;
                cmd.id = t[1].ToLowerInvariant();
                if (!TryPosition(t[2], out cmd.position)) { Warn(warnings, lineNo, "Unknown position '" + t[2] + "'."); return null; }
                cmd.hasPosition = true;
                return cmd;

            case "expr":
            case "expression":
                if (!Need(t, 3, lineNo, warnings, "@expr <character> <expression>")) return null;
                cmd.type = StoryCommandType.Expression;
                cmd.id = t[1].ToLowerInvariant();
                cmd.expression = t[2].ToLowerInvariant();
                return cmd;

            case "fade":
                if (!Need(t, 2, lineNo, warnings, "@fade <in|out> [seconds]")) return null;
                cmd.type = StoryCommandType.Fade;
                cmd.fadeOut = t[1].ToLowerInvariant() == "out";
                if (t.Length > 2) TryFloat(t[2], out cmd.seconds);
                return cmd;

            case "wait":
                cmd.type = StoryCommandType.Wait;
                cmd.seconds = 1f;
                if (t.Length > 1) TryFloat(t[1], out cmd.seconds);
                return cmd;

            case "title":
                cmd.type = StoryCommandType.Title;
                string rest = body.Substring(t[0].Length).Trim();
                if (rest.Length == 0 || rest.ToLowerInvariant() == "clear") cmd.text = null;
                else SplitTranslation(rest, out cmd.text, out cmd.translation);
                return cmd;

            case "hidebox":
                cmd.type = StoryCommandType.HideBox;
                return cmd;

            case "choice":
                cmd.type = StoryCommandType.Choice;
                cmd.choices = new List<StoryChoice>();
                return cmd;

            case "label":
                if (!Need(t, 2, lineNo, warnings, "@label <name>")) return null;
                cmd.type = StoryCommandType.Label;
                cmd.id = t[1];
                return cmd;

            case "goto":
                if (!Need(t, 2, lineNo, warnings, "@goto <label>")) return null;
                cmd.type = StoryCommandType.Goto;
                cmd.id = t[1];
                return cmd;

            case "end":
                cmd.type = StoryCommandType.End;
                return cmd;
        }
        Warn(warnings, lineNo, "Unknown command '@" + t[0] + "'.");
        return null;
    }

    private static void Validate(List<StoryCommand> commands, List<string> warnings)
    {
        var labels = new HashSet<string>();
        foreach (StoryCommand c in commands)
            if (c.type == StoryCommandType.Label && !labels.Add(c.id))
                Warn(warnings, c.lineNumber, "Duplicate label '" + c.id + "'.");
        foreach (StoryCommand c in commands)
        {
            if (c.type == StoryCommandType.Goto && !labels.Contains(c.id))
                Warn(warnings, c.lineNumber, "Unknown label '" + c.id + "'.");
            if (c.type != StoryCommandType.Choice) continue;
            if (c.choices.Count == 0) Warn(warnings, c.lineNumber, "@choice has no options.");
            foreach (StoryChoice o in c.choices)
                if (o.target != null && !labels.Contains(o.target))
                    Warn(warnings, c.lineNumber, "Choice targets unknown label '" + o.target + "'.");
        }
    }

    private static bool TryPosition(string s, out StagePosition position)
    {
        switch (s.ToLowerInvariant())
        {
            case "left": position = StagePosition.Left; return true;
            case "right": position = StagePosition.Right; return true;
            case "center": case "centre": case "middle": position = StagePosition.Center; return true;
        }
        position = StagePosition.Center;
        return false;
    }

    private static bool TryFloat(string s, out float value)
    { return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value); }

    private static bool Need(string[] t, int count, int lineNo, List<string> warnings, string usage)
    {
        if (t.Length >= count) return true;
        Warn(warnings, lineNo, "Usage: " + usage);
        return false;
    }

    private static void Warn(List<string> warnings, int lineNo, string message)
    { if (warnings != null) warnings.Add("line " + lineNo + ": " + message); }
}
