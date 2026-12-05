using System;
using UnityEngine;

// Connects the story to the existing game:
//   Main Menu > Start > Intro story > (existing countdown + dance) > Results > CONTINUE > Ending story > Ending screen.
// Panel switching and starting the dance stay in UIManager; the ending choice reuses ResultsUI's rank logic.
public class StoryFlow : MonoBehaviour
{
    public enum EndingOverride { UseRank, ForceGood, ForceBad }

    [Header("References")]
    [SerializeField] private UIManager uiManager;
    [SerializeField] private StoryDirector director;
    [SerializeField] private EndingUI endingUI;
    [SerializeField] private GameFlow gameFlow;

    [Header("Story scripts (Assets/DanceGame/Story)")]
    [SerializeField] private TextAsset introScript;
    [SerializeField] private TextAsset goodEndingScript;
    [SerializeField] private TextAsset badEndingScript;

    [Header("Ending choice")]
    [Tooltip("Ranks (from ResultsUI.CalculateRank) that lead to the Good Ending.")]
    [SerializeField] private string[] goodEndingRanks = { "S", "A", "B" };
    [Tooltip("Testing aid: force an ending regardless of the performance.")]
    [SerializeField] private EndingOverride endingOverride = EndingOverride.UseRank;

    [Header("Ending screens")]
    [SerializeField] private EndingScreen goodScreen = new EndingScreen();
    [SerializeField] private EndingScreen badScreen = new EndingScreen
    {
        title = "AUDITION FAILED…",
        description = "BUT DON'T GIVE UP!",
        retryLabel = "TRY AGAIN",
        backgroundTop = new Color(0.04f, 0.05f, 0.14f),
        backgroundBottom = new Color(0.23f, 0.17f, 0.36f),
        titleColor = new Color(0.85f, 0.8f, 1f),
        characterColor = new Color(1f, 0.43f, 0.78f),
        characterLabel = "SA RA",
    };

    public bool HasIntro => director != null && introScript != null;
    public bool HasEndings => director != null && endingUI != null;

    public void PlayIntro()
    {
        if (!HasIntro) { uiManager.StartPerformanceFromStory(); return; }
        director.Play(introScript, uiManager.StartPerformanceFromStory);
    }

    // Must be called while GameFlow still holds the final counts (before the game is reset).
    public bool IsGoodEnding()
    {
        if (endingOverride == EndingOverride.ForceGood) return true;
        if (endingOverride == EndingOverride.ForceBad) return false;
        if (gameFlow == null) return false;
        string rank = ResultsUI.CalculateRank(gameFlow.PerfectCount, gameFlow.GoodCount, gameFlow.MissCount);
        return Array.IndexOf(goodEndingRanks, rank) >= 0;
    }

    public void PlayEnding(bool good)
    {
        EndingScreen screen = good ? goodScreen : badScreen;
        TextAsset script = good ? goodEndingScript : badEndingScript;
        Action showScreen = () =>
        {
            uiManager.ShowEnding();
            if (endingUI != null) endingUI.Show(screen);
        };
        if (director != null && script != null) director.Play(script, showScreen);
        else showScreen();
    }
}
