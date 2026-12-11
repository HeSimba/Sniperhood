using UnityEngine;
using TMPro;

public class ArtefactCounter : MonoBehaviour
{
    [SerializeField] private TMP_Text counter;
    private int usualCtollected = 0;
    private int unusualCtollected = 0;
    private int legendaryCtollected = 0;

    private void Start()
    {
        UpdateUI();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Usual artefact"))
        {
            usualCtollected++;
            Destroy(other.gameObject);
        }
        else if (other.CompareTag("Unusual artefact"))
        {
            unusualCtollected++;
            Destroy(other.gameObject);
        }
        else if (other.CompareTag("Legendary artefact"))
        {
            legendaryCtollected++;
            Destroy(other.gameObject);
        }
        UpdateUI();
    }

    private void UpdateUI()
    {
        if (counter != null)
        {
            counter.text = $"Usual artefacts: {usualCtollected}\n" +
                $"Unusual artefacts: {unusualCtollected}\n" +
                $"Legendary artefacts: {legendaryCtollected}";
        }
    }
}
