using System.Collections;
using TMPro;
using UnityEngine;

public class investit : minigameController
{
    public bool tutorial;
    public int collectedMoney;
    public int requiredMoney;

    [SerializeField] private TMP_Text moneyCounterText;
    [SerializeField] private GameObject tutorialRoot;
    [SerializeField] private Transform timerBar;

    private const float gameTime = 20f;
    private const float tutorialTime = 10f;

    private minigameSpawner _spawner;
    private bool _running;

    private float _elapsed;
    private Vector3 _barFullScale;
    private float _barLeftEdge;
    private float _barSpriteMinX;

    //Start
    public void StartGame()
    {
        _spawner = GameObject.Find("game").transform.Find("investitSpawner").GetComponent<minigameSpawner>();

        _barFullScale = timerBar.localScale;
        _barSpriteMinX = timerBar.GetComponent<SpriteRenderer>().sprite.bounds.min.x;
        _barLeftEdge = timerBar.localPosition.x + _barSpriteMinX * _barFullScale.x;

        if (tutorial) StartCoroutine(Tutorial());
        else BeginGame();
    }

    private IEnumerator Tutorial()
    {
        tutorialRoot.SetActive(true);
        _spawner.enabled = false;

        yield return new WaitForSecondsRealtime(tutorialTime);

        tutorialRoot.SetActive(false);
        BeginGame();
    }

    private void BeginGame()
    {
        _running = true;
        _spawner.enabled = true;
    }

    //Timer
    protected override void MgUpdate()
    {
        if (!_running) return;

        _elapsed += Time.deltaTime;

        float fraction = Mathf.Clamp01(1f - _elapsed / gameTime);
        Vector3 scale = _barFullScale;
        scale.x *= fraction;
        timerBar.localScale = scale;

        Vector3 position = timerBar.localPosition;
        position.x = _barLeftEdge - _barSpriteMinX * scale.x;
        timerBar.localPosition = position;

        if (collectedMoney >= requiredMoney || _elapsed >= gameTime) StartCoroutine(Finish());
    }

    //Counter
    public void UpdateCounter()
    {
        moneyCounterText.text = collectedMoney + "/" + requiredMoney;
    }

    //End
    private IEnumerator Finish()
    {
        _running = false;
        _spawner.enabled = false;

        yield return new WaitForSeconds(2);
        // ANIMATION: success feedback

        if (collectedMoney >= requiredMoney) AssignmentManager.Instance.Improve("Finance");
        else AssignmentManager.Instance.Worsen("Finance");

        ClassroomInput.Instance.CloseMinigame(true);
    }
}