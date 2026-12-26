using UnityEngine;

// The player's own results, saved on their computer or in their browser
public static class Statistics
{
    // Put before the saved names. Singleplayer has none, so results from before multiplayer still count.
    public const string Singleplayer = "";
    public const string Multiplayer = "Multiplayer";

    public static void SaveResult(string category, bool hasWon)
    {
        Add(category + (hasWon ? "GamesWon" : "GamesLost"));

        if (hasWon) { Add(category + "WinStreak"); }
        else { PlayerPrefs.SetInt(category + "WinStreak", 0); }

        PlayerPrefs.SetInt(category + "BestWinStreak", Mathf.Max(GetBestWinStreak(category), GetWinStreak(category)));
        PlayerPrefs.Save(); // A browser tab can be closed without the game getting time to save
    }

    static void Add(string key)
    {
        PlayerPrefs.SetInt(key, PlayerPrefs.GetInt(key) + 1);
    }

    public static void Delete(string category)
    {
        PlayerPrefs.DeleteKey(category + "GamesWon");
        PlayerPrefs.DeleteKey(category + "GamesLost");
        PlayerPrefs.DeleteKey(category + "WinStreak");
        PlayerPrefs.DeleteKey(category + "BestWinStreak");
        PlayerPrefs.Save();
    }

    public static int GetGamesWon(string category)
    {
        return PlayerPrefs.GetInt(category + "GamesWon");
    }

    public static int GetGamesLost(string category)
    {
        return PlayerPrefs.GetInt(category + "GamesLost");
    }

    public static int GetWinStreak(string category)
    {
        return PlayerPrefs.GetInt(category + "WinStreak");
    }

    public static int GetBestWinStreak(string category)
    {
        return PlayerPrefs.GetInt(category + "BestWinStreak");
    }
}
