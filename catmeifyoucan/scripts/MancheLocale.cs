using Godot;
using System.Linq;

/// <summary>
/// Déroulement d'une manche (solo ou multijoueur coopératif).
/// Le serveur est l'arbitre : il gère le chrono, les captures et la victoire,
/// puis prévient les clients par RPC. Chaque pair affiche le HUD de SA souris.
/// </summary>
public partial class MancheLocale : CanvasLayer
{
    public static MancheLocale? Instance { get; private set; }

    [Export] public Node3D[] Fromages { get; set; } = System.Array.Empty<Node3D>();

    // AUDIO
    [ExportGroup("Audio")]
    [Export] private AudioCue? _gameplayMusic;
    [Export] private AudioCue? _defeatMusic;
    [Export] private AudioCue? _countdownSound;

    private const double Duree = 300;
    private const double AttenteMaxJoueurs = 20;
    private const string SceneVictoire = "res://scene/VictoryCinematic.tscn";
    private CanvasLayer? _interfaceVictoire;
    private double _restant = Duree;
    private double _attente;
    private double _compte = -1;
    private double _prochaineSynchro;
    private bool _departEnvoye;
    private bool _demarree;
    private bool _terminee;

    private Taniere _taniere = null!;
    private Chat _chat = null!;
    private AgentController _agent = null!;
    private Area3D _capture = null!;
    private PartieReseau _partie = null!;
    private NetworkManager _reseau = null!;
    private Godot.Collections.Array<Node> _refuges = null!;

    private Control _fin = null!;
    private Control _pause = null!;
    private Label _statut = null!;
    private Label _danger = null!;
    private Label _objectif = null!;
    private Label _joueurs = null!;
    private Label _ip = null!;
    private Label _decompte = null!;
    private Label _annonce = null!;
    private Label _attenteHote = null!;
    private Button _rejouer = null!;
    private Tween? _tweenAnnonce;

    public bool EnCours => _demarree && !_terminee;

    /// <summary>
    /// Les souris n'obéissent que pendant la manche, hors menu pause.
    /// </summary>
    public bool PeutBouger => EnCours && !_pause.Visible;

    public override void _EnterTree() => Instance = this;

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;

        if (IsInstanceValid(_taniere))
            _taniere.ScoreChanged -= SurDepot;

        if (IsInstanceValid(_reseau))
            _reseau.JoueurPret -= SurJoueurPretTardif;
    }

    public override void _Ready()
    {
        _reseau = NetworkManager.Instance;
        _partie = GetNode<PartieReseau>("../PartieReseau");
        _taniere = GetNode<Taniere>("../Taniere");
        _chat = GetNode<Chat>("../Chat");
        _capture = GetNode<Area3D>("../Chat/Capture");
        _agent = GetNode<AgentController>("../Chat/AgentController");
        _refuges = GetTree().GetNodesInGroup("refuges");

        _fin = GetNode<Control>("Fin");
        _pause = GetNode<Control>("Pause");
        _statut = GetNode<Label>("Infos/Statut");
        _danger = GetNode<Label>("Infos/Danger");
        _objectif = GetNode<Label>("Infos/Objectif");
        _joueurs = GetNode<Label>("Infos/Joueurs");
        _ip = GetNode<Label>("IP");
        _decompte = GetNode<Label>("Decompte");
        _annonce = GetNode<Label>("Annonce");

        _attenteHote = GetNode<Label>(
            "Fin/Centre/Panneau/Marge/Contenu/AttenteHote"
        );

        _rejouer = GetNode<Button>(
            "Fin/Centre/Panneau/Marge/Contenu/Rejouer"
        );

        _taniere.ScoreChanged += SurDepot;
        _partie.JoueurParti += SurJoueurParti;
        _reseau.JoueurPret += SurJoueurPretTardif;
        _rejouer.Pressed += NouvelleManche;

        GetNode<Button>(
            "Fin/Centre/Panneau/Marge/Contenu/Menu"
        ).Pressed += () => _reseau.RetourMenu();

        GetNode<Button>(
            "Pause/Centre/Panneau/Marge/Contenu/Reprendre"
        ).Pressed += () => BasculerPause(false);

        GetNode<Button>(
            "Pause/Centre/Panneau/Marge/Contenu/Menu"
        ).Pressed += () => _reseau.RetourMenu();

        // Le chat attend le « 3, 2, 1 ».
        _chat.Gele = true;

        _ip.Visible = _reseau.EnLigne;

        _ip.Text =
            $"IP de la partie : {_reseau.AdresseHote}   ·   port {NetworkManager.Port}";

        _decompte.Text = _reseau.EnLigne
            ? "En attente des autres souris…"
            : "";

        AfficherStatut();

        // AUDIO : arrêter la musique du menu.
        AudioManager.Instance?.StopAll();
    }

    // ---------------------------------------------------------------- Boucle

    public override void _Process(double delta)
    {
        if (_terminee) return;

        if (!_demarree)
        {
            AttendreDepart(delta);
            return;
        }

        _restant = System.Math.Max(0, _restant - delta);

        AfficherStatut();
        AfficherHud();

        if (!Multiplayer.IsServer()) return;

        if ((_prochaineSynchro -= delta) <= 0)
        {
            _prochaineSynchro = 1;

            _partie.RpcPrets(
                this,
                MethodName.SynchroTemps,
                _restant
            );
        }

        if (_restant <= 0)
            Fin("Temps écoulé ! Le chat garde la cuisine.");
    }

    private void AttendreDepart(double delta)
    {
        if (Multiplayer.IsServer() && !_departEnvoye)
        {
            _attente += delta;

            bool tousPrets = _reseau.Joueurs().All(_reseau.EstPret);

            if (tousPrets || _attente > AttenteMaxJoueurs)
            {
                _departEnvoye = true;

                _partie.RpcPrets(
                    this,
                    MethodName.Demarrer,
                    3.0
                );
            }
        }

        if (_compte < 0) return;

        _compte -= delta;

        int chiffre = Mathf.CeilToInt(_compte);

        _decompte.Text = _compte > 0
            ? chiffre.ToString()
            : "";

        if (_compte <= 0)
        {
            _demarree = true;
            _chat.Gele = false;

            // AUDIO : démarrage de la manche.
            AudioManager.Instance?.PlayMusic(_gameplayMusic);

            Annoncer("Fromage ! Ramène tout à la tanière dorée.");
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!EnCours || !Multiplayer.IsServer()) return;

        foreach (var souris in _partie.ToutesLesSouris())
        {
            if (souris.Attrapee ||
                EstCachee(souris) ||
                !_capture.OverlapsBody(souris))
                continue;

            _partie.RpcPrets(
                this,
                MethodName.Attraper,
                souris.PeerId
            );
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_terminee || !@event.IsActionPressed("menu_pause"))
            return;

        BasculerPause(!_pause.Visible);

        GetViewport().SetInputAsHandled();
    }

    private void BasculerPause(bool afficher)
    {
        // Pas de vraie pause en ligne :
        // le monde continue pour les autres joueurs.

        _pause.Visible = afficher;

        Input.MouseMode = afficher
            ? Input.MouseModeEnum.Visible
            : Input.MouseModeEnum.Captured;

        if (afficher)
        {
            GetNode<Button>(
                "Pause/Centre/Panneau/Marge/Contenu/Reprendre"
            ).GrabFocus();
        }
    }

    // ---------------------------------------------------------------- RPC (serveur -> tous)

    [Rpc(
    MultiplayerApi.RpcMode.Authority,
    CallLocal = true,
    TransferMode = MultiplayerPeer.TransferModeEnum.Reliable
    )]
    private void Demarrer(double compte)
    {
        if (_demarree || _terminee || _compte >= 0) return;

        _compte = compte;

        if (compte > 0)
        {
            AudioManager.Instance?.PlaySfx(_countdownSound);
        }
        else
        {
            _demarree = true;
            _chat.Gele = false;
            _decompte.Text = "";

            AudioManager.Instance?.PlayMusic(_gameplayMusic);
        }
    }

    [Rpc(
        MultiplayerApi.RpcMode.Authority,
        CallLocal = true,
        TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered
    )]
    private void SynchroTemps(double restant) => _restant = restant;

    [Rpc(
        MultiplayerApi.RpcMode.Authority,
        CallLocal = true,
        TransferMode = MultiplayerPeer.TransferModeEnum.Reliable
    )]
    private void Attraper(long peerId)
    {
        var souris = _partie.SourisDe(peerId);

        if (souris == null || souris.Attrapee) return;

        souris.MarquerAttrapee();

        _chat.GetNode<AnimationAnimal>("Visuel")
            .JouerTemporaire("Attack", 1.2);

        Annoncer(souris.EstLocale
            ? "Le chat t’a attrapé !"
            : $"{NomJoueur(peerId)} s’est fait attraper !");

        if (!Multiplayer.IsServer()) return;

        // Il savoure sa prise : laisse une chance aux autres.
        _chat.Pause(1.5);

        VerifierDefaite();
    }

    [Rpc(
        MultiplayerApi.RpcMode.Authority,
        CallLocal = true,
        TransferMode = MultiplayerPeer.TransferModeEnum.Reliable
    )]
    private void JoueurQuitte(long peerId)
    {
        _partie.SourisDe(peerId)?.LacherFromage();

        Annoncer($"{NomJoueur(peerId)} a quitté la partie.");
    }

    [Rpc(
        MultiplayerApi.RpcMode.Authority,
        CallLocal = true,
        TransferMode = MultiplayerPeer.TransferModeEnum.Reliable
    )]
    private void Terminer(string message, bool victoire)
    {
        if (_terminee) return;

        _terminee = true;

        // AUDIO : arrêter les bruits de pas de toutes les souris.
        foreach (var souris in _partie.ToutesLesSouris())
        {
            souris.ArreterBruitsDePas();
        }

        // AUDIO : arrêter la musique de la partie.
        AudioManager.Instance?.StopMusic();

        // AUDIO : jouer la musique de défaite uniquement.
        if (!victoire)
        {
            AudioManager.Instance?.PlayMusic(_defeatMusic);
        }

        if (victoire)
        {
            Callable.From(AfficherCinematiqueVictoire).CallDeferred();
        }

        _pause.Hide();
        _decompte.Text = "";

        GetNode<Label>(
            "Fin/Centre/Panneau/Marge/Contenu/Resultat"
        ).Text = message;

        bool hote = Multiplayer.IsServer();

        _rejouer.Visible = hote;
        _attenteHote.Visible = !hote;

        _fin.Show();

        GetTree().Paused = true;

        Input.MouseMode = Input.MouseModeEnum.Visible;

        if (hote)
        {
            _rejouer.GrabFocus();
        }
        else
        {
            GetNode<Button>(
                "Fin/Centre/Panneau/Marge/Contenu/Menu"
            ).GrabFocus();
        }
    }

    // ---------------------------------------------------------------- Serveur

    /// <summary>
    /// Rejouer proprement en ligne :
    /// 1) chaque client arrête d'envoyer sa souris,
    /// 2) le serveur retire les souris (despawn normal chez tout le monde),
    /// 3) on recharge la cuisine pour tous.
    /// Sans ça, des paquets de l'ancienne manche arrivent sur la nouvelle scène.
    /// </summary>
    private void NouvelleManche()
    {
        if (!Multiplayer.IsServer()) return;

        _rejouer.Disabled = true;

        // AUDIO : arrêter la musique de fin de manche.
        AudioManager.Instance?.StopAll();

        if (!_reseau.EnLigne)
        {
            _reseau.LancerPartie();
            return;
        }

        _partie.RpcPrets(this, MethodName.CouperSynchro);

        GetTree().CreateTimer(0.25, processAlways: true).Timeout += () =>
        {
            foreach (var souris in _partie.ToutesLesSouris())
                souris.QueueFree();

            GetTree().CreateTimer(
                0.25,
                processAlways: true
            ).Timeout += () => _reseau.LancerPartie();
        };
    }

    [Rpc(
        MultiplayerApi.RpcMode.Authority,
        CallLocal = true,
        TransferMode = MultiplayerPeer.TransferModeEnum.Reliable
    )]
    private void CouperSynchro()
    {
        var locale = _partie.SourisLocale;

        if (locale != null && !Multiplayer.IsServer())
        {
            locale.GetNode<MultiplayerSynchronizer>("Synchro")
                .PublicVisibility = false;
        }
    }

    private void Fin(string message, bool victoire = false)
    {
        if (!_terminee)
        {
            _partie.RpcPrets(
                this,
                MethodName.Terminer,
                message,
                victoire
            );
        }
    }

    private void VerifierDefaite(long ignorer = 0)
    {
        bool quelquUnEnVie = _partie.ToutesLesSouris()
            .Any(s => !s.Attrapee && s.PeerId != ignorer);

        if (quelquUnEnVie) return;

        Fin(_reseau.EnLigne && _reseau.Joueurs().Count > 1
            ? "Le chat a attrapé toutes les souris !"
            : "Le chat t’a attrapé !");
    }

    private void SurJoueurParti(long peerId)
    {
        if (_terminee) return;

        _partie.RpcPrets(
            this,
            MethodName.JoueurQuitte,
            peerId
        );

        if (EnCours)
            VerifierDefaite(peerId);
    }

    /// <summary>
    /// Un joueur qui finit de charger après le départ
    /// rejoint la manche en cours.
    /// </summary>
    private void SurJoueurPretTardif(long peerId)
    {
        if (!Multiplayer.IsServer() ||
            peerId == 1 ||
            !_departEnvoye)
            return;

        RpcId(peerId, MethodName.Demarrer, 0.0);
        RpcId(peerId, MethodName.SynchroTemps, _restant);
    }

    private void SurDepot(int score, long peerId)
    {
        AfficherStatut();

        var souris = _partie.SourisDe(peerId);

        Annoncer(souris != null && souris.EstLocale
            ? $"Fromage livré ! ({score}/{Fromages.Length})"
            : $"{NomJoueur(peerId)} a livré un fromage ! ({score}/{Fromages.Length})");

        // AUDIO : distinguer la victoire de la défaite.
        if (Multiplayer.IsServer() && score >= Fromages.Length)
        {
            Fin("Victoire ! Tous les fromages sont livrés.", true);
        }
    }

    // ---------------------------------------------------------------- Affichage

    private bool EstCachee(Node3D corps)
    {
        foreach (Area3D refuge in _refuges)
        {
            if (refuge.OverlapsBody(corps))
                return true;
        }

        return false;
    }

    private string NomJoueur(long peerId)
    {
        int numero = _partie.SourisDe(peerId)?.Numero
            ?? _reseau.NumeroJoueur(peerId);

        return peerId == 1
            ? "L’hôte"
            : numero > 0
                ? $"La souris {numero}"
                : "Une souris";
    }

    private void AfficherStatut()
    {
        int secondes = Mathf.CeilToInt(_restant);

        _statut.Text =
            $"Fromage : {_taniere.Score}/{Fromages.Length}     Temps : {secondes / 60}:{secondes % 60:00}";
    }

    private void AfficherHud()
    {
        var souris = _partie.SourisLocale;

        if (_reseau.EnLigne)
        {
            var toutes = _partie.ToutesLesSouris().ToList();

            _joueurs.Text =
                $"Souris en vie : {toutes.Count(s => !s.Attrapee)}/{toutes.Count}";
        }

        if (souris == null) return;

        if (souris.Attrapee)
        {
            _objectif.Text =
                "Tu t’es fait attraper… Encourage les autres souris !";

            _danger.Text = "";

            return;
        }

        if (souris.CanHoldItem)
        {
            _objectif.Text =
                "E : prendre le fromage   ·   Maj : marcher   ·   Échap : menu";
        }
        else if (_taniere.InteractionZone.OverlapsBody(souris))
        {
            _objectif.Text =
                "E : déposer le fromage dans la tanière";
        }
        else
        {
            _objectif.Text =
                $"Rejoins le trou au contour doré   ·   {souris.GlobalPosition.DistanceTo(_taniere.GlobalPosition):0} m";
        }

        if (EstCachee(souris))
        {
            _danger.Text = "À l’abri";
        }
        else if (_agent.NomCible == souris.Name)
        {
            _danger.Text =
                (AgentController.Etat)_agent.EtatReseau switch
                {
                    AgentController.Etat.Alerte =>
                        "Le chat t’a repéré ! Cherche un trou dans le mur.",

                    AgentController.Etat.Poursuite =>
                        "Le chat te poursuit !",

                    _ => ""
                };
        }
        else
        {
            _danger.Text = "";
        }
    }

    private void Annoncer(string texte)
    {
        _annonce.Text = texte;
        _annonce.Modulate = Colors.White;
        _annonce.PivotOffset = _annonce.Size / 2;
        _annonce.Scale = new Vector2(1.15f, 1.15f);

        _tweenAnnonce?.Kill();

        _tweenAnnonce = CreateTween();

        _tweenAnnonce.TweenProperty(
            _annonce,
            "scale",
            Vector2.One,
            0.25
        ).SetTrans(Tween.TransitionType.Back)
         .SetEase(Tween.EaseType.Out);

        _tweenAnnonce.TweenInterval(2.2);

        _tweenAnnonce.TweenProperty(
            _annonce,
            "modulate:a",
            0f,
            0.6
        );
    }

    private void AfficherCinematiqueVictoire()
	{
		var scene = GD.Load<PackedScene>(SceneVictoire);

		if (scene == null)
		{
			GD.PushError("Impossible de charger la cinématique.");
			_fin.Show();
			return;
		}

		Hide();

		_interfaceVictoire = new CanvasLayer
		{
			Layer = 100,
			ProcessMode = ProcessModeEnum.Always
		};

		AddChild(_interfaceVictoire);

		var conteneur = new SubViewportContainer
		{
			Stretch = true
		};

		_interfaceVictoire.AddChild(conteneur);

		conteneur.SetAnchorsAndOffsetsPreset(
			Control.LayoutPreset.FullRect
		);

		var viewport = new SubViewport
		{
			OwnWorld3D = true,
			RenderTargetUpdateMode =
				SubViewport.UpdateMode.Always
		};

		conteneur.AddChild(viewport);

		var cinematique = scene.Instantiate<VictoryCinematic>();

		cinematique.RejouerPartie = NouvelleManche;
		cinematique.RejouerCinematique = RelancerCinematique;
		cinematique.PeutRejouer = Multiplayer.IsServer();

		viewport.AddChild(cinematique);
	}
	
	private void RelancerCinematique()
	{
		_interfaceVictoire?.QueueFree();
		_interfaceVictoire = null;

		Callable.From(AfficherCinematiqueVictoire).CallDeferred();
	}
}
