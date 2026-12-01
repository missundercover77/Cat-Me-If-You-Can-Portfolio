using Godot;
using System.Collections.Generic;

/// <summary>
/// Équivalent du GameWorld du prototype, pour la cuisine.
/// - Le serveur fait apparaître une souris par joueur (MultiplayerSpawner).
/// - Un joueur n'est synchronisé qu'une fois sa scène chargée (« prêt ») :
///   sans ça, Godot envoie des paquets vers des nœuds qui n'existent pas encore
///   chez le client et la synchronisation casse définitivement.
/// - Fonctionne aussi hors-ligne (F6 sur la scène) : on est alors le serveur, seul.
/// </summary>
public partial class PartieReseau : Node
{
    public static PartieReseau? Instance { get; private set; }

    [Export] public PackedScene SceneSouris { get; set; } = null!;
    [Export] public Node3D Joueurs { get; set; } = null!;
    /// <summary>Synchroniseurs déjà présents dans la scène (ex. : le chat).</summary>
    [Export] public MultiplayerSynchronizer[] SynchrosScene { get; set; } = System.Array.Empty<MultiplayerSynchronizer>();
    [Export] public Vector3 PointApparition { get; set; } = new(-15f, 0.3f, 9f);

    /// <summary>Émis sur chaque pair quand sa propre souris apparaît.</summary>
    public event System.Action<Souris>? SourisLocaleApparue;
    /// <summary>Émis sur le serveur juste avant qu'un joueur parti ne soit retiré.</summary>
    public event System.Action<long>? JoueurParti;

    private NetworkManager _reseau = null!;

    public Souris? SourisLocale => SourisDe(Multiplayer.GetUniqueId());

    public override void _EnterTree() => Instance = this;

    public override void _Ready()
    {
        _reseau = NetworkManager.Instance;
        foreach (var synchro in SynchrosScene)
            synchro.AddVisibilityFilter(Callable.From<long, bool>(VisiblePour));

        Joueurs.ChildEnteredTree += SurNouvelleSouris;
        _reseau.JoueurPret += SurJoueurPret;
        Multiplayer.PeerDisconnected += SurDeconnexion;

        if (Multiplayer.IsServer())
            foreach (long peer in _reseau.PeersPrets)
                SurJoueurPret(peer);

        _reseau.SignalerPret();
    }

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
        _reseau.JoueurPret -= SurJoueurPret;
        Multiplayer.PeerDisconnected -= SurDeconnexion;
    }

    /// <summary>Le serveur n'envoie rien à un pair tant que sa scène n'est pas prête.</summary>
    private bool VisiblePour(long peer) => !Multiplayer.IsServer() || peer == 1 || _reseau.EstPret(peer);

    public Souris? SourisDe(long peerId) => Joueurs.GetNodeOrNull<Souris>(peerId.ToString());

    public IEnumerable<Souris> ToutesLesSouris()
    {
        foreach (Node enfant in Joueurs.GetChildren())
            if (enfant is Souris s && !s.IsQueuedForDeletion()) yield return s;
    }

    /// <summary>
    /// RPC vers tous les pairs prêts + exécution locale. À utiliser à la place de Rpc()
    /// pour les nœuds de la scène, afin de ne rien envoyer à un pair encore en chargement.
    /// </summary>
    public void RpcPrets(Node noeud, StringName methode, params Variant[] args)
    {
        if (!Multiplayer.IsServer()) return;
        foreach (long peer in _reseau.PeersPrets)
            if (peer != 1 && peer != Multiplayer.GetUniqueId())
                noeud.RpcId(peer, methode, args);
        noeud.Call(methode, args);
    }

    // ---------------------------------------------------------------- Serveur

    private void SurJoueurPret(long peerId)
    {
        if (!Multiplayer.IsServer()) return;
        FaireApparaitre(peerId);
        // Débloque l'envoi (apparitions + synchro) vers ce pair.
        foreach (var synchro in SynchrosScene) synchro.UpdateVisibility((int)peerId);
        foreach (var souris in ToutesLesSouris())
            souris.GetNode<MultiplayerSynchronizer>("Synchro").UpdateVisibility((int)peerId);
    }

    private void FaireApparaitre(long peerId)
    {
        string nom = peerId.ToString();
        if (Joueurs.HasNode(nom)) return;

        var souris = SceneSouris.Instantiate<Souris>();
        souris.Name = nom;
        souris.GetNode<MultiplayerSynchronizer>("Synchro").AddVisibilityFilter(Callable.From<long, bool>(VisiblePour));
        PlacerAuDepart(souris, peerId);
        Joueurs.AddChild(souris, true);
    }

    /// <summary>
    /// Point de départ d'une souris, calculé pareil sur tous les pairs.
    /// Le propriétaire s'y place lui-même : Godot n'envoie pas l'état initial
    /// d'un synchroniseur dont le serveur n'est pas l'autorité.
    /// </summary>
    public void PlacerAuDepart(Node3D souris, long peerId)
    {
        int index = Mathf.Max(0, _reseau.NumeroJoueur(peerId) - 1);
        souris.Position = PointApparition + new Vector3((index % 2) * 1.2f, 0f, (index / 2) * 1.2f - 0.6f);
        souris.Rotation = new Vector3(0f, -Mathf.Pi / 2f, 0f); // face à la pièce
    }

    private void SurDeconnexion(long peerId)
    {
        if (!Multiplayer.IsServer()) return;
        JoueurParti?.Invoke(peerId);
        SourisDe(peerId)?.QueueFree();
    }

    // ---------------------------------------------------------------- Tous

    private void SurNouvelleSouris(Node noeud)
    {
        if (noeud is Souris souris && souris.PeerId == Multiplayer.GetUniqueId())
            // Différé : laisse la souris finir son _Ready (caméra, etc.).
            Callable.From(() => SourisLocaleApparue?.Invoke(souris)).CallDeferred();
    }
}
