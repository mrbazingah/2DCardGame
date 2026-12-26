using System;
using TMPro;
using UnityEngine;

public class StatisticsManager : MonoBehaviour
{
    [Serializable]
    class CategoryTexts
    {
        public TextMeshProUGUI gamesWon, gamesLost, winStreak, bestWinStreak;
    }

    [SerializeField] CategoryTexts singleplayer, multiplayer;

    void Start()
    {
        LoadStats();
    }

    void LoadStats()
    {
        LoadCategory(singleplayer, Statistics.Singleplayer);
        LoadCategory(multiplayer, Statistics.Multiplayer);
    }

    void LoadCategory(CategoryTexts texts, string category)
    {
        texts.gamesWon.text = Statistics.GetGamesWon(category).ToString();
        texts.gamesLost.text = Statistics.GetGamesLost(category).ToString();
        texts.winStreak.text = Statistics.GetWinStreak(category).ToString();
        texts.bestWinStreak.text = Statistics.GetBestWinStreak(category).ToString();
    }

    public void DeleteStats()
    {
        Statistics.Delete(Statistics.Singleplayer);
        Statistics.Delete(Statistics.Multiplayer);

        LoadStats();
    }
}
