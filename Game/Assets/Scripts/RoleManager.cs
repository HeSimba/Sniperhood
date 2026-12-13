using System.Net;
using System.Net.Sockets;
using UnityEngine;
using UnityEngine.UIElements;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;

public class RoleManager : NetworkBehaviour
{
    [Header("Test")]
    [SerializeField] private bool allowSinglePlayerTest = true;
    [Header("UI və Kamera")]
    [SerializeField] private UIDocument uiDocument;
    [SerializeField] private Camera menuCamera;

    [Header("Prefab-lar")]
    [SerializeField] private GameObject sniperPrefab;
    [SerializeField] private GameObject spotterPrefab;

    [Header("Random Spawn Nöqtələri")]
    [SerializeField] private Transform[] sniperSpawns;
    [SerializeField] private Transform[] spotterSpawns;

    // ulong.MaxValue = rol boşdur
    private NetworkVariable<ulong> sniperId = new NetworkVariable<ulong>(ulong.MaxValue);
    private NetworkVariable<ulong> spotterId = new NetworkVariable<ulong>(ulong.MaxValue);

    private VisualElement rootElement, connectionPanel, rolePanel;
    private Button hostBtn, clientBtn, sniperBtn, spotterBtn, startBtn;
    private TextField ipField;
    private Label hostIpLabel, statusLabel, sniperState, spotterState, roleHint;

    
    private void OnEnable()
    {
        var root = uiDocument.rootVisualElement;

        rootElement = root.Q<VisualElement>("root");
        connectionPanel = root.Q<VisualElement>("connection-panel");
        hostBtn = root.Q<Button>("host-button");
        clientBtn = root.Q<Button>("client-button");
        ipField = root.Q<TextField>("ip-field");
        hostIpLabel = root.Q<Label>("host-ip-label");
        statusLabel = root.Q<Label>("status-label");

        rolePanel = root.Q<VisualElement>("role-panel");
        sniperBtn = root.Q<Button>("sniper-button");
        spotterBtn = root.Q<Button>("spotter-button");
        sniperState = root.Q<Label>("sniper-state");
        spotterState = root.Q<Label>("spotter-state");
        startBtn = root.Q<Button>("start-button");
        roleHint = root.Q<Label>("role-hint");

        hostIpLabel.text = "Sənin IP: " + GetLocalIPv4();

        hostBtn.clicked += OnHostClicked;
        clientBtn.clicked += OnClientClicked;
        sniperBtn.clicked += () => SelectRoleServerRpc(true);
        spotterBtn.clicked += () => SelectRoleServerRpc(false);
        startBtn.clicked += OnStartGameClicked;
    }

    private void OnHostClicked()
    {
        NetworkManager.Singleton.StartHost();
        SwitchToRolePanel();
    }

    private void OnClientClicked()
    {
        var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
        transport.ConnectionData.Address = ipField.value.Trim();

        statusLabel.text = "Qoşulur...";
        NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
        NetworkManager.Singleton.StartClient();
    }

    private void OnClientConnected(ulong clientId)
    {
        if (clientId == NetworkManager.Singleton.LocalClientId)
        {
            SwitchToRolePanel();
        }
    }

    private void SwitchToRolePanel()
    {
        connectionPanel.AddToClassList("hidden");
        rolePanel.RemoveFromClassList("hidden");
        UpdateRoleUI();
    }

    public override void OnNetworkSpawn()
    {
        sniperId.OnValueChanged += (_, _) => UpdateRoleUI();
        spotterId.OnValueChanged += (_, _) => UpdateRoleUI();
        UpdateRoleUI();
    }

    [ServerRpc(RequireOwnership = false)]
    private void SelectRoleServerRpc(bool isSniper, ServerRpcParams rpcParams = default)
    {
        ulong sender = rpcParams.Receive.SenderClientId;

        if (isSniper)
        {
            if (sniperId.Value == ulong.MaxValue)
            {
                if (spotterId.Value == sender) spotterId.Value = ulong.MaxValue;
                sniperId.Value = sender;
            }
        }
        else
        {
            if (spotterId.Value == ulong.MaxValue)
            {
                if (sniperId.Value == sender) sniperId.Value = ulong.MaxValue;
                spotterId.Value = sender;
            }
        }
    }

    private void UpdateRoleUI()
    {
        if (NetworkManager.Singleton == null) return;
        ulong myId = NetworkManager.Singleton.LocalClientId;

        bool sniperTaken = sniperId.Value != ulong.MaxValue;
        bool iAmSniper = sniperId.Value == myId;
        sniperBtn.SetEnabled(!sniperTaken || iAmSniper);
        sniperState.text = iAmSniper ? "Sən seçdin" : (sniperTaken ? "Tutulub" : "Boşdur");
        sniperBtn.EnableInClassList("role-mine", iAmSniper);

        bool spotterTaken = spotterId.Value != ulong.MaxValue;
        bool iAmSpotter = spotterId.Value == myId;
        spotterBtn.SetEnabled(!spotterTaken || iAmSpotter);
        spotterState.text = iAmSpotter ? "Sən seçdin" : (spotterTaken ? "Tutulub" : "Boşdur");
        spotterBtn.EnableInClassList("role-mine", iAmSpotter);

        bool readyToStart = allowSinglePlayerTest
            ? (sniperTaken || spotterTaken)
            : (sniperTaken && spotterTaken);

        startBtn.SetEnabled(IsHost && readyToStart);
        roleHint.text = readyToStart
            ? (IsHost ? "Hazırdır! Başlaya bilərsən." : "Host-un başlatması gözlənilir...")
            : (allowSinglePlayerTest ? "Ən azı 1 rol seç" : "İki rol da seçilməlidir");
    }

    private void OnStartGameClicked()
    {
        if (!IsServer) return;

        bool hasSniper = sniperId.Value != ulong.MaxValue;
        bool hasSpotter = spotterId.Value != ulong.MaxValue;

        Transform sniperPoint = null;
        Transform spotterPoint = null;

        if (hasSniper && hasSpotter && sniperSpawns != null && sniperSpawns.Length > 0 && spotterSpawns != null && spotterSpawns.Length > 0)
        {
            PickFarthestSpawnPair(out sniperPoint, out spotterPoint);
        }
        else
        {
            if (hasSniper && sniperSpawns != null && sniperSpawns.Length > 0)
                sniperPoint = sniperSpawns[Random.Range(0, sniperSpawns.Length)];
            if (hasSpotter && spotterSpawns != null && spotterSpawns.Length > 0)
                spotterPoint = spotterSpawns[Random.Range(0, spotterSpawns.Length)];
        }

        if (hasSniper && sniperPoint != null)
        {
            Quaternion rot = LookAtParkCenter(sniperPoint.position, sniperPoint.rotation);
            GameObject sniper = Instantiate(sniperPrefab, sniperPoint.position, rot);
            sniper.GetComponent<NetworkObject>().SpawnAsPlayerObject(sniperId.Value);
        }

        if (hasSpotter && spotterPoint != null)
        {
            Quaternion rot = LookAtParkCenter(spotterPoint.position, spotterPoint.rotation);
            GameObject spotter = Instantiate(spotterPrefab, spotterPoint.position, rot);
            spotter.GetComponent<NetworkObject>().SpawnAsPlayerObject(spotterId.Value);
        }

        HideMenuClientRpc();
    }

    private void PickFarthestSpawnPair(out Transform bestSniper, out Transform bestSpotter)
    {
        bestSniper = sniperSpawns[0];
        bestSpotter = spotterSpawns[0];
        float maxDistSqr = -1f;

        foreach (var sn in sniperSpawns)
        {
            if (sn == null) continue;
            foreach (var sp in spotterSpawns)
            {
                if (sp == null) continue;
                float dSqr = (sn.position - sp.position).sqrMagnitude;
                if (dSqr > maxDistSqr)
                {
                    maxDistSqr = dSqr;
                    bestSniper = sn;
                    bestSpotter = sp;
                }
            }
        }

        Debug.Log($"[RoleManager] Selected farthest spawn pair: {bestSniper.name} & {bestSpotter.name} (dist={Mathf.Sqrt(maxDistSqr):F1}m)");
    }

    private static Quaternion LookAtParkCenter(Vector3 pos, Quaternion fallback)
    {
        Vector3 toPark = Vector3.zero - pos;
        return toPark.sqrMagnitude > 0.01f
            ? Quaternion.LookRotation(toPark.normalized, Vector3.up)
            : fallback;
    }

    [ClientRpc]
    private void HideMenuClientRpc()
    {
        rootElement.AddToClassList("hidden");
        if (menuCamera != null) menuCamera.gameObject.SetActive(false);
    }

    private string GetLocalIPv4()
    {
        foreach (var ip in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
        {
            if (ip.AddressFamily == AddressFamily.InterNetwork)
                return ip.ToString();
        }
        return "127.0.0.1";
    }
}