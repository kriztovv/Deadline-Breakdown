using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class disclaimerController : MonoBehaviour
{
    [SerializeField] private List<CanvasGroup> canvasGroups;
    [SerializeField] private AudioClip sfx1;
    [SerializeField] private AudioClip sfx2;

    //Screen sequence
    private IEnumerator Start()
    {
        for (int i = 0; i < canvasGroups.Count; i++)
        {
            CanvasGroup canvas = canvasGroups[i];
            bool isVideo = i == 0;

            if (!isVideo)
            {
                AudioClip clip = i == 1 ? sfx1 : sfx2;
                SFXManager.instance.PlaySFX(clip, transform, 0.2f);
            }

            //Fade in
            while (canvas.alpha < 1)
            {
                canvas.alpha = Mathf.Lerp(canvas.alpha, 2, Time.deltaTime * 2);
                yield return null;
            }
            canvas.alpha = 1;

            yield return new WaitForSeconds(isVideo ? 6.5f : 3f);

            //Fade out
            while (canvas.alpha > 0)
            {
                canvas.alpha = Mathf.Lerp(canvas.alpha, -1, Time.deltaTime);
                yield return null;
            }
            canvas.alpha = 0;

            yield return new WaitForSeconds(0.5f);
        }

        SceneManager.LoadScene("RoomScene");
    }
}