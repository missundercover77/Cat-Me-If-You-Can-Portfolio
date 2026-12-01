using Godot;
using System;

/// <summary>
/// Cinématique de victoire autonome pour Cat Me If You Can!
/// Script généré et amélioré avec l'assistance de l'intelligence artificielle.
/// </summary>
public partial class VictoryCinematic : Node3D
{
    [Export] public NodePath MousePath { get; set; } = new NodePath("Souris");
    [Export] public NodePath CheesePath { get; set; } = new NodePath("Fromage");
    [Export] public float DureeApproche { get; set; } = 3.0f;

    [ExportGroup("Scenes")]

    [Export(PropertyHint.File, "*.tscn")]
    public string NiveauPath { get; set; } =
        "res://scene/partie_cuisine.tscn";

    [Export(PropertyHint.File, "*.tscn")]
    public string MenuPrincipalPath { get; set; } =
        "res://scene/menu_principal.tscn";

    [ExportGroup("Audio")]
    [Export] private AudioCue? _victoryMusic;

    public Action? RejouerPartie { get; set; }

    public bool PeutRejouer { get; set; } = true;

    private Node3D _mouse = null!;
    private Node3D _cheese = null!;
    private AnimationPlayer? _animationPlayer;
    private Control _victoryUi = null!;
    private bool _started;
    private Camera3D _camera = null!;
    private ColorRect _fade = null!;
    private CpuParticles3D _confetti = null!;

    public override void _Ready()
    {
        // Permet à la cinématique de fonctionner même si
        // la manche principale est en pause.
        ProcessMode = ProcessModeEnum.Always;

        _mouse = GetNodeOrNull<Node3D>(MousePath);
        _cheese = GetNodeOrNull<Node3D>(CheesePath);

        if (_mouse == null || _cheese == null)
        {
            GD.PushError(
                "La scène doit contenir les nœuds Souris et Fromage."
            );

            return;
        }

        // AUDIO : arrêter les anciens sons de la partie.
        AudioManager.Instance?.StopAll();

        // AUDIO : jouer la musique de victoire.
        AudioManager.Instance?.PlayMusic(_victoryMusic);

        // Le GLB peut importer son AnimationPlayer
        // à l'intérieur du modèle.
        _animationPlayer = _mouse.FindChild(
            "AnimationPlayer",
            true,
            false
        ) as AnimationPlayer;

        _camera = GetNode<Camera3D>("Camera3D");
        _confetti = GetNode<CpuParticles3D>("Confetti");

        Input.MouseMode = Input.MouseModeEnum.Visible;

        CreateVictoryInterface();

        Tween intro = CreateTween();

        intro.TweenProperty(
            _fade,
            "modulate:a",
            0f,
            0.9f
        );

        intro.TweenCallback(
            Callable.From(() => _fade.Hide())
        );

        StartCinematic();
    }

    /// <summary>
    /// Démarre la cinématique de victoire.
    /// </summary>
    private void StartCinematic()
    {
        if (_started) return;

        _started = true;

        // Le jeu est déjà terminé :
        // on joue la scène sans contrôle du joueur.
        PlayAnimation("Idle");

        Tween cameraMove = CreateTween().SetParallel(true);

        cameraMove.SetTrans(Tween.TransitionType.Sine)
                  .SetEase(Tween.EaseType.InOut);

        cameraMove.TweenProperty(
            _camera,
            "position",
            new Vector3(0.2f, 1.8f, 4.6f),
            DureeApproche + 1f
        );

        cameraMove.TweenProperty(
            _camera,
            "rotation",
            new Vector3(-0.24f, 0.04f, 0),
            DureeApproche + 1f
        );

        Vector3 destination = new Vector3(
            0.45f,
            _mouse.Position.Y,
            _mouse.Position.Z
        );

        Tween approach = CreateTween();

        approach.SetTrans(Tween.TransitionType.Sine);
        approach.SetEase(Tween.EaseType.InOut);

        approach.TweenCallback(
            Callable.From(() => PlayAnimation("Walk"))
        );

        approach.TweenProperty(
            _mouse,
            "position",
            destination,
            DureeApproche
        );

        approach.TweenCallback(
            Callable.From(Celebrate)
        );
    }

    /// <summary>
    /// Anime la célébration de la souris.
    /// </summary>
    private void Celebrate()
    {
        PlayAnimation("Idle");

        _confetti.Emitting = true;

        Tween celebration = CreateTween();

        celebration.SetTrans(Tween.TransitionType.Sine);
        celebration.SetEase(Tween.EaseType.InOut);

        // Petit mouvement de joie, sans dépendre
        // d'une animation supplémentaire.

        celebration.TweenProperty(
            _mouse, "rotation:y", -1.5708f, 0.25f
        );

        celebration.TweenProperty(
            _mouse, "position:y", 0.22f, 0.22f
        );

        celebration.TweenProperty(
            _mouse, "position:y", 0.0f, 0.22f
        );

        celebration.TweenProperty(
            _mouse, "position:y", 0.32f, 0.22f
        );

        celebration.TweenProperty(
            _mouse, "position:y", 0.0f, 0.22f
        );

        celebration.TweenProperty(
            _mouse, "rotation:z", 0.12f, 0.18f
        );

        celebration.TweenProperty(
            _mouse, "rotation:z", -0.12f, 0.18f
        );

        celebration.TweenProperty(
            _mouse, "rotation:z", 0.0f, 0.18f
        );

        celebration.TweenCallback(
            Callable.From(EatCheese)
        );
    }

    /// <summary>
    /// Anime la souris lorsqu'elle mange le fromage.
    /// </summary>
    private void EatCheese()
    {
        Tween eating = CreateTween();

        eating.SetTrans(Tween.TransitionType.Sine);
        eating.SetEase(Tween.EaseType.InOut);

        // La souris se penche légèrement vers le fromage.
        eating.TweenProperty(
            _mouse, "rotation:z", 0.2f, 0.3f
        );

        eating.TweenInterval(0.35f);

        eating.TweenProperty(
            _cheese, "scale", Vector3.Zero, 0.65f
        );

        eating.TweenCallback(Callable.From(() =>
        {
            _cheese.Visible = false;

            _mouse.Rotation = new Vector3(
                0,
                -1.5708f,
                0
            );

            ShowVictoryScreen();
        }));
    }

    /// <summary>
    /// Recherche et joue une animation de la souris.
    /// </summary>
    private void PlayAnimation(string animationName)
    {
        if (_animationPlayer == null)
        {
            GD.Print(
                "Aucun AnimationPlayer trouvé dans le modèle de souris."
            );

            return;
        }

        foreach (
            StringName availableAnimation
            in _animationPlayer.GetAnimationList()
        )
        {
            if (availableAnimation.ToString().Equals(
                animationName,
                StringComparison.OrdinalIgnoreCase
            ))
            {
                _animationPlayer.Play(availableAnimation);

                return;
            }
        }

        GD.Print(
            $"Animation '{animationName}' introuvable. " +
            "Les mouvements de remplacement seront utilisés."
        );
    }

    /// <summary>
    /// Crée l'interface affichée à la fin de la cinématique.
    /// </summary>
    private void CreateVictoryInterface()
    {
        CanvasLayer layer = new CanvasLayer();

        layer.Name = "VictoryCanvas";

        AddChild(layer);

        _victoryUi = new Control();

        _victoryUi.Name = "VictoryUI";

        layer.AddChild(_victoryUi);

        _victoryUi.SetAnchorsAndOffsetsPreset(
            Control.LayoutPreset.FullRect
        );

        _victoryUi.Visible = false;

        // Transition d'ouverture.
        _fade = new ColorRect
        {
            Color = new Color(0.06f, 0.035f, 0.02f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };

        layer.AddChild(_fade);

        _fade.SetAnchorsAndOffsetsPreset(
            Control.LayoutPreset.FullRect
        );

        // Arrière-plan de l'interface.
        ColorRect overlay = new ColorRect();

        overlay.Color = new Color(
            0.04f,
            0.06f,
            0.04f,
            0.58f
        );

        _victoryUi.AddChild(overlay);

        overlay.SetAnchorsAndOffsetsPreset(
            Control.LayoutPreset.FullRect
        );

        // Conteneur principal.
        VBoxContainer content = new VBoxContainer();

        _victoryUi.AddChild(content);

        content.SetAnchorsAndOffsetsPreset(
            Control.LayoutPreset.Center
        );

        content.OffsetLeft = -240;
        content.OffsetRight = 240;
        content.OffsetTop = -145;
        content.OffsetBottom = 145;

        content.Alignment = BoxContainer.AlignmentMode.Center;

        content.AddThemeConstantOverride(
            "separation",
            22
        );

        // Titre.
        Label title = new Label();

        title.Text = "VICTOIRE !";
        title.HorizontalAlignment = HorizontalAlignment.Center;

        title.AddThemeFontSizeOverride("font_size", 44);

        title.AddThemeColorOverride(
            "font_color",
            new Color(1.0f, 0.86f, 0.35f)
        );

        content.AddChild(title);

        // Sous-titre.
        Label subtitle = new Label();

        subtitle.Text =
            "Mission accomplie : fromage à l’abri !";

        subtitle.HorizontalAlignment =
            HorizontalAlignment.Center;

        subtitle.AddThemeFontSizeOverride(
            "font_size",
            18
        );

        subtitle.AddThemeColorOverride(
            "font_color",
            Colors.White
        );

        content.AddChild(subtitle);

        // ------------------------------------------------
        // Bouton : aller au menu principal.
        // ------------------------------------------------

        Button menu = new Button();

        menu.Text = "Aller au menu principal";

        menu.CustomMinimumSize = new Vector2(280, 42);

        menu.SizeFlagsHorizontal =
            Control.SizeFlags.ShrinkCenter;

        // Appelle la méthode de retour au menu.
        menu.Pressed += LoadMenuPrincipal;

        StyleButton(menu);

        content.AddChild(menu);

        // ------------------------------------------------
        // Bouton : rejouer la partie.
        // ------------------------------------------------

        Button replay = new Button();

        replay.Text = "Rejouer la partie";

        replay.Disabled = !PeutRejouer;

        // En multijoueur, seul l'hôte peut relancer.
        if (!PeutRejouer)
        {
            replay.Text = "En attente de l'hôte...";
        }

        replay.CustomMinimumSize = new Vector2(280, 42);

        replay.SizeFlagsHorizontal =
            Control.SizeFlags.ShrinkCenter;

        // Appelle la méthode de relance de la partie.
        replay.Pressed += RelancerPartie;

        StyleButton(replay);

        content.AddChild(replay);
    }

    /// <summary>
    /// Affiche progressivement l'écran de victoire.
    /// </summary>
    private void ShowVictoryScreen()
    {
        _victoryUi.Modulate = new Color(1, 1, 1, 0);

        _victoryUi.Visible = true;

        CreateTween().TweenProperty(
            _victoryUi,
            "modulate:a",
            1f,
            0.8f
        );
    }

    /// <summary>
    /// Quitte la cinématique et retourne au menu principal.
    /// </summary>
    private void LoadMenuPrincipal()
    {
        // AUDIO : arrêter la musique de victoire.
        AudioManager.Instance?.StopAll();

        // Retirer la pause de l'arborescence.
        GetTree().Paused = false;

        // Rendre le curseur visible.
        Input.MouseMode = Input.MouseModeEnum.Visible;

        // Utiliser le gestionnaire réseau du projet
        // pour quitter correctement la partie.
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.RetourMenu();

            return;
        }

        // Solution de remplacement si la cinématique
        // est exécutée indépendamment.
        if (ResourceLoader.Exists(MenuPrincipalPath))
        {
            Error resultat = GetTree().ChangeSceneToFile(
                MenuPrincipalPath
            );

            if (resultat != Error.Ok)
            {
                GD.PushError(
                    "Impossible de charger le menu : " + resultat
                );
            }
        }
        else
        {
            GD.PushWarning(
                "Menu principal introuvable : " + MenuPrincipalPath
            );
        }
    }

    /// <summary>
    /// Relance une nouvelle partie.
    /// </summary>
    private void RelancerPartie()
    {
        // Seul l'hôte peut relancer en multijoueur.
        if (!PeutRejouer)
            return;

        // AUDIO : arrêter la musique de victoire.
        AudioManager.Instance?.StopAll();

        // Si la cinématique est intégrée à la manche,
        // utiliser la logique de relance existante.
        if (RejouerPartie != null)
        {
            RejouerPartie.Invoke();

            return;
        }

        // Sinon, charger directement le niveau.
        if (ResourceLoader.Exists(NiveauPath))
        {
            GetTree().Paused = false;

            Error resultat = GetTree().ChangeSceneToFile(
                NiveauPath
            );

            if (resultat != Error.Ok)
            {
                GD.PushError(
                    "Impossible de charger le niveau : " + resultat
                );
            }
        }
        else
        {
            GD.PushWarning(
                "Niveau introuvable : " + NiveauPath
            );
        }
    }

    /// <summary>
    /// Applique le style visuel aux boutons.
    /// </summary>
    private void StyleButton(Button button)
    {
        foreach (
            string state in new[] { "normal", "hover", "pressed" }
        )
        {
            var style = new StyleBoxFlat();

            style.BgColor = state == "normal"
                ? new Color("6b4326")
                : new Color("a86b32");

            style.SetCornerRadiusAll(12);

            button.AddThemeStyleboxOverride(
                state,
                style
            );
        }

        button.AddThemeFontSizeOverride(
            "font_size",
            19
        );
    }
}