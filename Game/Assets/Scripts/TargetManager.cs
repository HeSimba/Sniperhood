using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Picks the hidden target NPC on the server, shares it with all clients,
/// triggers NPC panic on missed shots, resolves shots/escapes (Victory / Defeat),
/// and supports restarting rounds.
/// </summary>
public class TargetManager : NetworkBehaviour
{
    public enum EndReason
    {
        None,
        TargetEliminated,
        WrongPersonShot,
        TargetEscaped
    }

    public static TargetManager Instance { get; private set; }

    public NPCIdentity[] npcs;
    public Transform[] exitPoints;

    public NetworkVariable<int> targetNpcId = new NetworkVariable<int>(
        -1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NetworkVariable<bool> gameEnded = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NetworkVariable<bool> panicActive = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    /// <summary>(won, reason): true = Victory, false = Defeat (WrongPersonShot or TargetEscaped)</summary>
    public static event System.Action<bool, EndReason> OnGameEnded;

    /// <summary>Fired on all clients when NPC panic begins.</summary>
    public static event System.Action OnPanicStarted;

    /// <summary>Fired on all clients when a round is restarted.</summary>
    public static event System.Action OnRoundReset;

    static readonly Vector3[] DefaultParkExits =
    {
        new Vector3(0f, 0f, 18.5f),
        new Vector3(0f, 0f, -18.5f),
        new Vector3(18.5f, 0f, 0f),
        new Vector3(-18.5f, 0f, 0f)
    };

    void Awake()
    {
        Instance = this;
    }

    void OnEnable()
    {
        Instance = this;
    }

    public override void OnNetworkSpawn()
    {
        Instance = this;

        if (IsServer)
        {
            PickRandomTarget();
            gameEnded.Value = false;
            panicActive.Value = false;
        }
    }

    public override void OnNetworkDespawn()
    {
        if (Instance == this) Instance = null;
    }

    private void PickRandomTarget()
    {
        if (npcs == null || npcs.Length == 0) return;

        int prev = targetNpcId.Value;
        int chosen = npcs[Random.Range(0, npcs.Length)].npcId;

        if (npcs.Length > 1 && chosen == prev)
        {
            for (int tries = 0; tries < 5 && chosen == prev; tries++)
                chosen = npcs[Random.Range(0, npcs.Length)].npcId;
        }

        targetNpcId.Value = chosen;
    }

    private Vector3 GetRandomExitPoint()
    {
        if (exitPoints != null && exitPoints.Length > 0)
        {
            Transform chosen = exitPoints[Random.Range(0, exitPoints.Length)];
            if (chosen != null) return chosen.position;
        }
        return DefaultParkExits[Random.Range(0, DefaultParkExits.Length)];
    }

    public string GetTargetDescription()
    {
        bool en = GameSettings.CurrentLanguage == GameSettings.Language.EN;
        string loading = en ? "Loading target..." : "Hədəf yüklənir...";

        if (npcs == null || targetNpcId.Value < 0)
            return loading;

        foreach (var n in npcs)
        {
            if (n != null && n.npcId == targetNpcId.Value)
            {
                if (en && !string.IsNullOrWhiteSpace(n.descriptionEn))
                    return n.descriptionEn;
                return n.description;
            }
        }
        return loading;
    }

    [ServerRpc(RequireOwnership = false)]
    public void NotifyShotFiredServerRpc()
    {
        if (gameEnded.Value || panicActive.Value) return;

        panicActive.Value = true;
        var walkers = FindObjectsByType<NPCWalker>(FindObjectsSortMode.None);
        foreach (var w in walkers)
        {
            if (w != null && w.IsSpawned)
                w.TriggerPanic(GetRandomExitPoint());
        }

        AnnouncePanicClientRpc();
    }

    [ClientRpc]
    private void AnnouncePanicClientRpc()
    {
        Debug.Log("[TargetManager] PANIC! NPCs are fleeing toward exits.");
        OnPanicStarted?.Invoke();
    }

    /// <summary>Called server-side by NPCWalker when the target NPC reaches an exit.</summary>
    public void OnTargetEscaped()
    {
        if (!IsServer || gameEnded.Value) return;

        gameEnded.Value = true;
        AnnounceResultClientRpc(false, EndReason.TargetEscaped);
    }

    [ServerRpc(RequireOwnership = false)]
    public void SubmitShotServerRpc(int hitNpcId)
    {
        if (gameEnded.Value) return;

        gameEnded.Value = true;
        bool won = (hitNpcId == targetNpcId.Value);
        EndReason reason = won ? EndReason.TargetEliminated : EndReason.WrongPersonShot;
        AnnounceResultClientRpc(won, reason);
    }

    [ClientRpc]
    private void AnnounceResultClientRpc(bool won, EndReason reason)
    {
        Debug.Log(won ? "VICTORY!" : ("DEFEAT! Reason: " + reason));
        OnGameEnded?.Invoke(won, reason);
    }

    [ServerRpc(RequireOwnership = false)]
    public void RestartRoundServerRpc()
    {
        PickRandomTarget();
        gameEnded.Value = false;
        panicActive.Value = false;

        var walkers = FindObjectsByType<NPCWalker>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var w in walkers)
        {
            if (w != null && w.IsSpawned)
                w.ResetNPC();
        }

        ResetRoundClientRpc();
    }

    [ClientRpc]
    private void ResetRoundClientRpc()
    {
        Debug.Log("[TargetManager] Round reset! New target selected and NPCs restored.");
        OnRoundReset?.Invoke();
    }
}
