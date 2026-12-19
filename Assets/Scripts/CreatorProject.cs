using System;
using System.Collections.Generic;

public enum CreatorMode { Japanese, LongPassage, EnglishWords }

[Serializable]
public sealed class CreatorProject
{
    public string id;
    public string title;
    public int timeSeconds = 60;
    public CreatorMode mode;
    public string backgroundColor = "#F3F2E9";
    public string backgroundFile = "";
    public string backgroundLabel = "";
    public string missSoundFile = "";
    public string missSoundLabel = "";
    public bool muteMissSound = true;
    public List<Question> questions = new List<Question>();
}

internal static class CreatorSession
{
    public static CreatorProject Selected;
    public static bool ReturnToEditor;
}
