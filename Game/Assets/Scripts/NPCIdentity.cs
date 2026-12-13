using UnityEngine;

/// <summary>
/// Identifies an NPC so the Spotter's description can be matched with the Sniper's target.
/// </summary>
public class NPCIdentity : MonoBehaviour
{
    public int npcId;

    [TextArea]
    public string description;

    [TextArea]
    public string descriptionEn;
}
