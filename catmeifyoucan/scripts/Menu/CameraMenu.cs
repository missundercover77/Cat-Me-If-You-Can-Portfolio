using Godot;

/// <summary>
/// Caméra « bande-annonce » du menu : enchaîne plusieurs plans autour du chat
/// (survol de la cuisine, caméra qui le suit, vue au ras du sol, plongée) avec des fondus.
/// </summary>
public partial class CameraMenu : Camera3D
{
    public enum Plan { Survol, Poursuite, RasDuSol, Plongee }

    [Export] public Node3D Chat { get; set; } = null!;
    [Export] public ColorRect Fondu { get; set; } = null!;
    [Export] public Vector3 CentrePiece { get; set; } = new(0, 0, 0);

    private Plan _plan = Plan.Survol;
    private double _tempsPlan;
    private double _dureePlan = 8;
    private double _horloge;
    private float _angle;
    private Vector3 _directionChat = Vector3.Forward;
    private Vector3 _dernierePosChat;
    private Vector3 _regard;
    private bool _enTransition;
    private readonly RandomNumberGenerator _hasard = new();

    public override void _Ready()
    {
        _hasard.Randomize();
        _angle = _hasard.RandfRange(0, Mathf.Tau);
        _dernierePosChat = Chat.GlobalPosition;
        Placer(1f);
        _regard = CentrePiece;
        Fondu.Color = new Color(0, 0, 0, 1);
        CreateTween().TweenProperty(Fondu, "color:a", 0f, 1.2);
    }

    /// <summary>Change de plan avec un fondu rapide (si on n'y est pas déjà).</summary>
    public void CouperSur(Plan plan)
    {
        if (_enTransition || plan == _plan) return;
        _enTransition = true;
        var t = CreateTween();
        t.TweenProperty(Fondu, "color:a", 1f, 0.28);
        t.TweenCallback(Callable.From(() =>
        {
            _plan = plan;
            _tempsPlan = 0;
            _dureePlan = plan == Plan.Poursuite ? 9 : _hasard.RandfRange(6.5f, 9f);
            Placer(1f); // saut net pendant le noir
        }));
        t.TweenProperty(Fondu, "color:a", 0f, 0.35);
        t.TweenCallback(Callable.From(() => _enTransition = false));
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _horloge += delta;
        _tempsPlan += delta;

        Vector3 deplacement = Chat.GlobalPosition - _dernierePosChat;
        deplacement.Y = 0;
        if (deplacement.LengthSquared() > 0.00005f)
            _directionChat = _directionChat.Lerp(deplacement.Normalized(), 1f - Mathf.Exp(-3f * dt)).Normalized();
        _dernierePosChat = Chat.GlobalPosition;

        if (_tempsPlan > _dureePlan)
            CouperSur(Suivant());

        Placer(1f - Mathf.Exp(-2.5f * dt));
    }

    private Plan Suivant()
    {
        Plan p;
        do p = (Plan)_hasard.RandiRange(0, 3);
        while (p == _plan);
        return p;
    }

    private void Placer(float lissage)
    {
        Vector3 chat = Chat.GlobalPosition;
        Vector3 cible;
        Vector3 regard;
        float fov = 62;
        float t = (float)_horloge;

        switch (_plan)
        {
            case Plan.Survol:
                float a = _angle + t * 0.12f;
                cible = CentrePiece + new Vector3(Mathf.Cos(a) * 15f, 9.5f + Mathf.Sin(t * 0.3f) * 0.8f, Mathf.Sin(a) * 12f);
                regard = CentrePiece.Lerp(chat, 0.35f);
                fov = 58;
                break;
            case Plan.Poursuite:
                cible = chat - _directionChat * 4.2f + Vector3.Up * 2.1f + _directionChat.Cross(Vector3.Up) * Mathf.Sin(t * 0.5f) * 0.8f;
                regard = chat + _directionChat * 2.5f + Vector3.Up * 0.3f;
                fov = 70;
                break;
            case Plan.RasDuSol:
                // Vue « de souris » : posée devant le chat, au ras du carrelage.
                cible = chat + _directionChat * 3.2f + _directionChat.Cross(Vector3.Up) * 1.2f + Vector3.Up * 0.35f - Vector3.Up * 0.8f;
                regard = chat + Vector3.Up * 0.2f;
                fov = 75;
                break;
            default: // Plongée
                float b = _angle + t * 0.2f;
                cible = chat + new Vector3(Mathf.Cos(b) * 2.5f, 11f, Mathf.Sin(b) * 2.5f);
                regard = chat;
                fov = 55;
                break;
        }

        cible = SansMur(regard, cible);
        // Léger tremblé « caméra à l'épaule ».
        cible += new Vector3(Mathf.Sin(t * 1.3f), Mathf.Sin(t * 1.7f + 1f), Mathf.Cos(t * 1.1f)) * 0.04f;
        GlobalPosition = GlobalPosition.Lerp(cible, lissage);
        _regard = _regard.Lerp(regard, lissage);
        Fov = Mathf.Lerp(Fov, fov, lissage);
        if (GlobalPosition.DistanceSquaredTo(_regard) > 0.01f)
            LookAt(_regard, Vector3.Up);
    }

    /// <summary>Rapproche la caméra si un mur ou un meuble se trouve entre elle et ce qu'elle filme.</summary>
    private Vector3 SansMur(Vector3 depuis, Vector3 vers)
    {
        var requete = PhysicsRayQueryParameters3D.Create(depuis, vers);
        requete.Exclude = new Godot.Collections.Array<Rid> { ((CollisionObject3D)Chat).GetRid() };
        var touche = GetWorld3D().DirectSpaceState.IntersectRay(requete);
        if (touche.Count == 0) return vers;
        Vector3 point = touche["position"].AsVector3();
        return point + (depuis - point).Normalized() * 0.4f;
    }
}
