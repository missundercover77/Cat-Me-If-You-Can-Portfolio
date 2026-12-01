using Godot;
using System;

/// <summary>
/// Souris jouable. En multijoueur, chaque souris s'appelle comme l'identifiant
/// réseau de son joueur (« 1 » pour l'hôte) : ce joueur en a l'autorité,
/// la déplace localement et sa position est répliquée aux autres.
/// </summary>
public partial class Souris : CharacterBody3D
{
    public const string Groupe = "souris_joueurs";

    [Export] public float MouseSensitivity { get; set; } = 0.0025f;
    [Export] public SpringArm3D CameraPivot { get; set; } = null!;
    [Export] public Node3D HoldPoint { get; set; } = null!;

    // AUDIO : ressources sonores.
    [ExportGroup("Audio")]

    [Export] private AudioCue? _jumpSound;
    [Export] private AudioCue? _damageSound;
    [Export] private AudioCue? _deathSound;
    [Export] private AudioCue? _footstepSound;
    [Export] private AudioCue? _holdSound;

    private AudioStreamPlayer? _footstepPlayer;

    public const float Speed = 4.0f;
    public const float JumpVelocity = 4.5f;

    private float _pitch;

    public Fromage? HeldItem { get; private set; }
    public bool CanHoldItem => HeldItem == null && !Attrapee;

    /// <summary>Identifiant réseau du joueur qui contrôle cette souris.</summary>
    public long PeerId { get; private set; } = 1;

    public bool EstLocale => IsMultiplayerAuthority();

    /// <summary>Numéro affiché (1 = hôte, 2, 3...), mémorisé à l'apparition.</summary>
    public int Numero { get; private set; }

    /// <summary>Attrapée par le chat : ne bouge plus et n'est plus une cible.</summary>
    public bool Attrapee { get; private set; }

    public override void _EnterTree()
    {
        if (long.TryParse(Name.ToString(), out long id))
        {
            PeerId = id;
            SetMultiplayerAuthority((int)id);
        }
    }

    public override void _Ready()
    {
        AddToGroup(Groupe);
        Numero = NetworkManager.Instance?.NumeroJoueur(PeerId) ?? 1;
        CameraPivot.AddExcludedObject(GetRid());

        var camera = CameraPivot.GetNode<Camera3D>("Camera3D");
        camera.Current = EstLocale;

        // Les souris des autres joueurs sont déplacées par la synchro réseau.
        SetPhysicsProcess(EstLocale);

        if (EstLocale)
        {
            Input.MouseMode = Input.MouseModeEnum.Captured;
            PartieReseau.Instance?.PlacerAuDepart(this, PeerId);
        }

        // AUDIO : configuration du bruit de pas.
        _footstepPlayer = GetNode<AudioStreamPlayer>("FootstepPlayer");

        _footstepPlayer.Bus = "SFX";

        if (_footstepSound?.Stream != null)
        {
            _footstepPlayer.Stream = _footstepSound.Stream;
            _footstepPlayer.VolumeDb = _footstepSound.VolumeDb;
            _footstepPlayer.PitchScale = _footstepSound.PitchScale;
        }
    }

    private bool PeutBouger => !Attrapee && (MancheLocale.Instance?.PeutBouger ?? true);

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!EstLocale) return;

        if (@event is InputEventMouseMotion motion && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            Look(motion);
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        Vector3 velocity = Velocity;

        if (!IsOnFloor())
        {
            velocity += GetGravity() * (float)delta;
        }

        bool peutBouger = PeutBouger;

        if (peutBouger && Input.IsActionJustPressed("deplacement_saut") && IsOnFloor())
        {
            velocity.Y = JumpVelocity;

            // AUDIO : son du saut.
            AudioManager.Instance?.PlaySfx(_jumpSound);
        }

        Vector2 inputDir = peutBouger
            ? Input.GetVector("deplacement_gauche", "deplacement_droite", "deplacement_avant", "deplacement_arriere")
            : Vector2.Zero;

        Vector3 direction = (Transform.Basis * new Vector3(inputDir.X, 0, inputDir.Y)).Normalized();

        if (direction != Vector3.Zero)
        {
            float vitesse = Input.IsActionPressed("marcher") ? 2f : Speed;
            velocity.X = direction.X * vitesse;
            velocity.Z = direction.Z * vitesse;
        }
        else
        {
            velocity.X = Mathf.MoveToward(Velocity.X, 0, Speed);
            velocity.Z = Mathf.MoveToward(Velocity.Z, 0, Speed);
        }

        Velocity = velocity;
        MoveAndSlide();

        // AUDIO : gestion du bruit de pas.
        GererBruitsDePas(inputDir);
    }

    private void Look(InputEventMouseMotion motion)
    {
        RotateY(-motion.Relative.X * MouseSensitivity);

        _pitch = Mathf.Clamp(
            _pitch - motion.Relative.Y * MouseSensitivity,
            Mathf.DegToRad(-45f),
            Mathf.DegToRad(30f)
        );

        CameraPivot.Rotation = new Vector3(_pitch, 0f, 0f);
    }

    public bool HoldItem(Fromage item)
    {
        if (item == null || !CanHoldItem || HoldPoint == null)
        {
            return false;
        }

        if (item.GetParent() != null)
        {
            item.GetParent()!.RemoveChild(item);
        }

        HoldPoint.AddChild(item);
        item.Position = Vector3.Zero;
        item.Rotation = Vector3.Zero;
        item.Visible = true;
        HeldItem = item;

        // AUDIO : son de récupération du fromage.
        
        AudioManager.Instance?.PlaySfx(_holdSound);
        

        return true;
    }

    public Fromage? ReleaseHeldItem()
    {
        Fromage? current = HeldItem;
        AudioManager.Instance?.PlaySfx(_holdSound);

        HeldItem = null;

        return current;
    }

    /// <summary>Repose le fromage tenu à son emplacement d'origine.</summary>
    public void LacherFromage()
    {
        ReleaseHeldItem()?.Reinitialiser();
        AudioManager.Instance?.PlaySfx(_holdSound);

    }

    /// <summary>Appelé sur tous les pairs quand le chat attrape cette souris.</summary>
    public void MarquerAttrapee()
    {
        if (Attrapee) return;
        _footstepPlayer?.Stop();

        LacherFromage();
        _footstepPlayer?.Stop();
        Attrapee = true;
        RemoveFromGroup(Groupe);

        // Les autres souris (et le chat) passent à travers le « corps ».
        CollisionLayer = 0;
        Velocity = Vector3.Zero;

        // AUDIO : son de mort de la souris.
        if (EstLocale)
        {
            AudioManager.Instance?.PlaySfx(_deathSound);
        }

        GetNode<AnimationAnimal>("Visuel").JouerFinale("Death");
    }

    /// <summary>
    /// Gère la lecture en boucle du bruit de pas.
    /// </summary>
    private void GererBruitsDePas(Vector2 inputDir)
    {
        bool doitJouer =
            EstLocale &&
            PeutBouger &&
            IsOnFloor() &&
            inputDir != Vector2.Zero &&
            _footstepPlayer.Stream != null;

        if (doitJouer)
        {
            if (!_footstepPlayer.Playing)
            {
                _footstepPlayer.Play();
            }
        }
        else
        {
            if (_footstepPlayer.Playing)
            {
                _footstepPlayer.Stop();
            }
        }
    }
    /// <summary>
    /// Arrête immédiatement le bruit de pas de la souris.
    /// </summary>
    public void ArreterBruitsDePas()
    {
        _footstepPlayer?.Stop();
    }
    
}