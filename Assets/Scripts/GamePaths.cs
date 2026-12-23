using System.IO;
using UnityEngine;

public static class GamePaths
{
    public static string root = Path.GetDirectoryName(Application.dataPath);

    /* CBD files */
    public static string cdbPath = Path.Combine(root, "Data/BabelCDB");

    public static string scriptPath = Path.Combine(root, "Data/CardScripts");

    public static string deckPath = Path.Combine(root, "Decks");

    public static string stringConfPath = Path.Combine(root, "strings.conf");

    public static string windbotPath = Path.Combine(root, "Data/windbot");
    public static string replayPath = Path.Combine(root, "Replays");

}