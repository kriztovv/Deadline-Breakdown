using TMPro;
using UnityEngine;

public class HighScoreText : MonoBehaviour
{
    private const string NewBestSuffix = "  NEW!";

    private TMP_Text _text;

    private void Awake()
    {
        _text = GetComponent<TMP_Text>();
    }

    //High score display
    private void OnEnable()
    {
        GameStats stats = GameStats.Instance;

        //No run yet, show the saved record
        if (stats == null)
        {
            _text.text = PlayerPrefs.GetInt(GameStats.HighScoreKey, 0).ToString();
            return;
        }

        bool newBest = stats.CommitHighScore();
        _text.text = stats.HighScore.ToString();
        if (newBest) _text.text += NewBestSuffix;
    }
}