using Godot;
using System.Collections.Generic;

/// <summary>
/// Autoload réseau (inspiré du prototype multijoueur).
/// Gère l'hébergement / la connexion ENet, le salon d'attente et le passage
/// menu -> partie. Toujours présent à /root/NetworkManager sur tous les pairs,
/// ce qui permet d'y placer des RPC utilisables même pendant un changement de scène.
/// </summary>
public partial class NetworkManager : Node
{
    public const int Port = 7000;
    public const int MaxPlayers = 4;
    public const string ScenePartie = "res://scene/partie_cuisine.tscn";
    public const string SceneMenu = "res://scene/menu_principal.tscn";

    [Signal] public delegate void HostStartedEventHandler();
    [Signal] public delegate void ConnectionSucceededEventHandler();
    [Signal] public delegate void ConnectionFailedEventHandler();
    [Signal] public delegate void ServerLeftEventHandler();
    [Signal] public delegate void JoueursChangedEventHandler();
    /// <summary>Émis sur le serveur quand un pair a fini de charger la partie.</summary>
    [Signal] public delegate void JoueurPretEventHandler(long peerId);

    public static NetworkManager Instance { get; private set; } = null!;

    /// <summary>Adresse affichée en jeu (IP de l'hôte, ou celle qu'on a rejointe).</summary>
    public string AdresseHote { get; private set; } = "";
    public bool EnLigne => Multiplayer.MultiplayerPeer is ENetMultiplayerPeer;
    public bool EnPartie { get; private set; }

    /// <summary>Message à afficher en revenant au menu (déconnexion, refus...).</summary>
    public string MessageMenu { get; set; } = "";

    private readonly HashSet<long> _prets = new();

    public override void _Ready()
    {
        Instance = this;
        ProcessMode = ProcessModeEnum.Always;
        Multiplayer.ConnectedToServer += OnConnectedToServer;
        Multiplayer.ConnectionFailed += OnConnectionFailed;
        Multiplayer.ServerDisconnected += OnServerDisconnected;
        Multiplayer.PeerConnected += OnPeerConnected;
        Multiplayer.PeerDisconnected += OnPeerDisconnected;
    }

    // ---------------------------------------------------------------- Adresse IP

    /// <summary>Meilleure IPv4 locale à communiquer aux amis (réseau local en priorité).</summary>
    public static string GetLocalIPv4()
    {
        var candidates = GetLocalIPv4s();
        return candidates.Count > 0 ? candidates[0] : "127.0.0.1";
    }

    /// <summary>IPv4 locales triées : 192.168.x, 10.x, 172.16-31.x, puis le reste.</summary>
    public static List<string> GetLocalIPv4s()
    {
        var resultat = new List<string>();
        foreach (string address in IP.GetLocalAddresses())
        {
            if (!address.Contains('.') || address.StartsWith("127.") || address.StartsWith("169.254."))
                continue;
            resultat.Add(address);
        }
        resultat.Sort((a, b) => Priorite(a).CompareTo(Priorite(b)));
        return resultat;
    }

    private static int Priorite(string ip)
    {
        if (ip.StartsWith("192.168.56.")) return 3; // adaptateur VirtualBox
        if (ip.StartsWith("192.168.")) return 0;
        if (ip.StartsWith("10.")) return 1;
        string[] p = ip.Split('.');
        if (p[0] == "172" && int.TryParse(p[1], out int b) && b >= 16 && b <= 31) return 2;
        return 4;
    }

    // ---------------------------------------------------------------- Connexion

    public Error Host()
    {
        Fermer();
        var peer = new ENetMultiplayerPeer();
        Error error = peer.CreateServer(Port, MaxPlayers);
        if (error != Error.Ok)
            return error;

        Multiplayer.MultiplayerPeer = peer;
        AdresseHote = GetLocalIPv4();
        EmitSignal(SignalName.HostStarted);
        EmitSignal(SignalName.JoueursChanged);
        return Error.Ok;
    }

    public Error Join(string address)
    {
        if (string.IsNullOrWhiteSpace(address))
            return Error.InvalidParameter;

        Fermer();
        var peer = new ENetMultiplayerPeer();
        Error error = peer.CreateClient(address.Trim(), Port);
        if (error != Error.Ok)
            return error;

        Multiplayer.MultiplayerPeer = peer;
        AdresseHote = address.Trim();
        return Error.Ok;
    }

    /// <summary>Coupe la connexion et revient en mode hors-ligne.</summary>
    public void Fermer()
    {
        if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer enet)
            enet.Close();
        Multiplayer.MultiplayerPeer = new OfflineMultiplayerPeer();
        EnPartie = false;
        _prets.Clear();
        AdresseHote = "";
    }

    /// <summary>Tous les joueurs (soi-même compris), triés par identifiant.</summary>
    public List<long> Joueurs()
    {
        var liste = new List<long> { Multiplayer.GetUniqueId() };
        if (EnLigne)
            foreach (int p in Multiplayer.GetPeers()) liste.Add(p);
        liste.Sort();
        return liste;
    }

    /// <summary>Numéro lisible (1 = hôte, 2, 3...) d'un pair.</summary>
    public int NumeroJoueur(long peerId)
    {
        int i = Joueurs().IndexOf(peerId);
        return i < 0 ? 0 : i + 1;
    }

    // ---------------------------------------------------------------- Partie

    /// <summary>Hôte : envoie tout le monde (lui compris) dans la partie.</summary>
    public void LancerPartie()
    {
        if (!Multiplayer.IsServer()) return;
        _prets.Clear();
        EnPartie = true;
        if (EnLigne)
            Rpc(MethodName.ChargerPartie);
        ChargerPartie();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ChargerPartie()
    {
        EnPartie = true;
        GetTree().Paused = false;
        GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, ScenePartie);
    }

    /// <summary>Appelé par la scène de partie une fois chargée, sur chaque pair.</summary>
    public void SignalerPret()
    {
        if (Multiplayer.IsServer())
            MarquerPret(1);
        else
            RpcId(1, MethodName.RecevoirPret);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RecevoirPret()
    {
        if (Multiplayer.IsServer())
            MarquerPret(Multiplayer.GetRemoteSenderId());
    }

    private void MarquerPret(long peerId)
    {
        if (_prets.Add(peerId))
            EmitSignal(SignalName.JoueurPret, peerId);
    }

    public bool EstPret(long peerId) => _prets.Contains(peerId);
    public IReadOnlyCollection<long> PeersPrets => _prets;

    /// <summary>Quitte la partie (et la connexion) pour revenir au menu principal.</summary>
    public void RetourMenu(string message = "")
    {
        Fermer();
        MessageMenu = message;
        GetTree().Paused = false;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, SceneMenu);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void Refuser(string raison)
    {
        CallDeferred(MethodName.RetourMenu, raison);
    }

    // ---------------------------------------------------------------- Signaux ENet

    private void OnConnectedToServer() => EmitSignal(SignalName.ConnectionSucceeded);

    // Ces signaux arrivent pendant le poll réseau : on change de pair en différé.
    private void OnConnectionFailed() => CallDeferred(MethodName.ApresEchec);

    private void ApresEchec()
    {
        Fermer();
        EmitSignal(SignalName.ConnectionFailed);
    }

    private void OnServerDisconnected() => CallDeferred(MethodName.ApresDepartHote);

    private void ApresDepartHote()
    {
        bool etaitEnPartie = EnPartie;
        Fermer();
        EmitSignal(SignalName.ServerLeft);
        if (etaitEnPartie)
            RetourMenu("L'hôte a quitté la partie.");
    }

    private void OnPeerConnected(long peerId)
    {
        if (Multiplayer.IsServer() && EnPartie)
        {
            // Pas d'arrivée en cours de manche : on renvoie poliment le joueur.
            RpcId(peerId, MethodName.Refuser, "Une partie est déjà en cours sur cet hôte. Réessaie à la fin de la manche.");
            GetTree().CreateTimer(0.5).Timeout += () =>
            {
                if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer enet && System.Array.IndexOf(Multiplayer.GetPeers(), (int)peerId) >= 0)
                    enet.DisconnectPeer((int)peerId);
            };
            return;
        }
        EmitSignal(SignalName.JoueursChanged);
    }

    private void OnPeerDisconnected(long peerId)
    {
        _prets.Remove(peerId);
        EmitSignal(SignalName.JoueursChanged);
    }
}
