using UnityEngine;

public class FailBanner : MonoBehaviour
{
    [SerializeField] private GameObject banner;

    private void OnEnable()
    {
        DeathSequence.Died += OnDied;
        AssignmentManager.SubjectFailed += OnSubjectFailed;
    }

    private void OnDisable()
    {
        DeathSequence.Died -= OnDied;
        AssignmentManager.SubjectFailed -= OnSubjectFailed;
    }

    //Showing the banner
    private void OnDied()
    {
        banner.SetActive(true);
    }

    private void OnSubjectFailed(string id)
    {
        banner.SetActive(true);
    }
}