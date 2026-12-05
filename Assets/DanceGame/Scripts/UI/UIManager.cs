using UnityEngine;

// Screen navigation:
// Main Menu -> Story intro -> Gameplay -> Results -> Story ending -> Ending screen.
// Panels are only activated/deactivated, never destroyed.
public class UIManager : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private GameObject storyPanel;
    [SerializeField] private GameObject gameplayPanel;
    [SerializeField] private GameObject resultsPanel;

    [Header("Gameplay")]
    [SerializeField] private GameFlow gameFlow;
    [Tooltip("Optional. The Kinect hand-touch flow (intro video -> song select -> confirm).")]
    [SerializeField] private AuditionFlow auditionFlow;
    [Tooltip("On: Start Performance goes through AuditionFlow's intro and hand-touch song selection.\n" +
             "Off: the countdown starts immediately.")]
    [SerializeField] private bool useKinectSongSelection = true;

    [Header("Story (visual novel)")]
    [Tooltip("Optional. When set, Start plays the story intro instead of showing the old Story panel.")]
    [SerializeField] private StoryFlow storyFlow;
    [SerializeField] private GameObject visualNovelPanel;
    [SerializeField] private GameObject endingPanel;

    private bool UsesAudition => auditionFlow != null && auditionFlow.isActiveAndEnabled;

    // Always open on the Main Menu, whatever active states were saved in the scene.
    private void Start()
    {
        SetPanels(true, false, false, false);
    }

    public void ShowMainMenu()
    {
        StopGame();
        SetPanels(true, false, false, false);
    }

    public void ShowStory()
    {
        if (storyFlow != null && storyFlow.HasIntro && visualNovelPanel != null)
        {
            SetPanels(false, false, false, false, visualNovel: true);
            storyFlow.PlayIntro();
        }
        else SetPanels(false, true, false, false);
    }

    public void StartPerformance()
    {
        SetPanels(false, false, true, false);
        if (UsesAudition)
        {
            if (useKinectSongSelection)
            {
                // PlayIntro only works from the Menu stage.
                if (auditionFlow.Stage != AuditionStage.Menu) auditionFlow.ReturnToMenu();
                auditionFlow.PlayIntro();
            }
            else auditionFlow.BeginPerformance();
        }
        else if (gameFlow != null) gameFlow.StartGame();
        else Debug.LogWarning("UIManager: no GameFlow assigned, gameplay will not start.", this);

        Debug.Log("Gameplay screen opened!");
    }

    // Called when the story intro ends: straight into the countdown (the story replaces song selection).
    public void StartPerformanceFromStory()
    {
        SetPanels(false, false, true, false);
        StartDance();
    }

    // Results are shown on top of the (still active) gameplay panel.
    public void ShowResults()
    {
        if (resultsPanel == null)
        {
            Debug.LogWarning("UIManager: Results Panel is not assigned.", this);
            return;
        }
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (storyPanel != null) storyPanel.SetActive(false);
        resultsPanel.SetActive(true);
    }

    // Results > CONTINUE: decide the ending from the finished performance, then play it.
    public void ContinueToEnding()
    {
        if (storyFlow == null || !storyFlow.HasEndings || visualNovelPanel == null)
        {
            ReturnToMainMenu();
            return;
        }
        bool good = storyFlow.IsGoodEnding(); // read before the game is reset
        StopGame();
        SetPanels(false, false, false, false, visualNovel: true);
        storyFlow.PlayEnding(good);
    }

    public void ShowEnding()
    {
        SetPanels(false, false, false, false, ending: true);
    }

    // Replays the same song immediately (no song selection, no story).
    public void Retry()
    {
        SetPanels(false, false, true, false);
        StartDance();
    }

    public void ReturnToMainMenu()
    {
        ShowMainMenu();
    }

    private void StartDance()
    {
        if (UsesAudition) auditionFlow.BeginPerformance();
        else if (gameFlow != null) gameFlow.StartGame();
        else Debug.LogWarning("UIManager: no GameFlow assigned, gameplay will not start.", this);
    }

    private void StopGame()
    {
        if (UsesAudition) auditionFlow.ReturnToMenu();
        else if (gameFlow != null && gameFlow.isActiveAndEnabled) gameFlow.ResetGame();
    }

    private void SetPanels(bool mainMenu, bool story, bool gameplay, bool results,
                           bool visualNovel = false, bool ending = false)
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(mainMenu);
        if (storyPanel != null) storyPanel.SetActive(story);
        if (gameplayPanel != null) gameplayPanel.SetActive(gameplay);
        if (resultsPanel != null) resultsPanel.SetActive(results);
        if (visualNovelPanel != null) visualNovelPanel.SetActive(visualNovel);
        if (endingPanel != null) endingPanel.SetActive(ending);
    }
}
