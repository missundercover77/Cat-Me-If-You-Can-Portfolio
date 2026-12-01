using Godot;

/// <summary>
/// Choisit l'animation (Idle / Walk / Run / Jump) selon le mouvement du corps.
/// En réseau, seul le pair qui a l'autorité calcule l'animation ; les autres
/// reçoivent <see cref="Clip"/> et la rotation du visuel via le MultiplayerSynchronizer.
/// </summary>
public partial class AnimationAnimal : Node3D
{
    private CharacterBody3D _corps;
    private AnimationPlayer _lecteur;
    private string _etat = "";
    private string _enAttente = "";
    private bool _finale;
    private double _finTemporaire;
    private double _horloge;

    /// <summary>Animal purement local (menu) : toujours animé ici, même connecté à un salon.</summary>
    [Export] public bool ToujoursLocal { get; set; }

    private bool EstAutorite => ToujoursLocal || IsMultiplayerAuthority();

    /// <summary>Animation en cours, répliquée sur le réseau.</summary>
    [Export]
    public string Clip
    {
        get => _etat;
        set
        {
            if (string.IsNullOrEmpty(value) || EstAutorite || _finale) return;

            if (_lecteur == null) _enAttente = value;
            else Jouer(value);
        }
    }

    public override void _Ready()
    {
        _corps = GetParent<CharacterBody3D>();

        _lecteur = (AnimationPlayer)FindChildren(
            "*", "AnimationPlayer", true, false
        )[0];

        foreach (string clip in new[] { "Idle", "Walk", "Run" })
            _lecteur.GetAnimation(clip).LoopMode = Animation.LoopModeEnum.Linear;    

        Jouer(_enAttente != "" ? _enAttente : "Idle");
    }

    public override void _PhysicsProcess(double delta)
    {
        _horloge += delta;

        if (_finale || _horloge < _finTemporaire || !EstAutorite) return;

        Vector3 mouvement = _corps.GlobalBasis.Inverse() * _corps.GetRealVelocity();

        mouvement.Y = 0;

        float vitesse = mouvement.Length();

        if (vitesse > 0.15f)
            Rotation = new Vector3(
                0,
                Mathf.Atan2(mouvement.X, mouvement.Z),
                0
            );

        if (!_corps.IsOnFloor() && Mathf.Abs(_corps.Velocity.Y) > 0.3f)
            Jouer("Jump");

        else if (_corps.IsOnFloor())
            Jouer(vitesse < 0.15f ? "Idle" : vitesse < 3.2f ? "Walk" : "Run");
    }

    /// <summary>Joue une dernière animation et fige l'animal (ex. : Death).</summary>
    public void JouerFinale(string nom)
    {
        _finale = true;
        _lecteur.ProcessMode = ProcessModeEnum.Always;
        Jouer(nom);
    }

    /// <summary>Joue une animation ponctuelle (ex. : Attack) puis reprend le cycle normal.</summary>
    public void JouerTemporaire(string nom, double duree)
    {
        _finTemporaire = _horloge + duree;
        _etat = "";
        Jouer(nom);
    }

    private void Jouer(string nom)
    {
        if (_etat == nom) return;

        _etat = nom;
        _lecteur.Play(nom, 0.08);
    }
}