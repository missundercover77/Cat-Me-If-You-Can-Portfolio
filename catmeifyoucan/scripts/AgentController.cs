using Godot;
using System.Collections.Generic;

public partial class AgentController : Node3D, IMouvementController
{
    public enum Etat { Patrouille, Alerte, Poursuite, Pistage, ApprocheCachette, AttenteCachette }
    [Export] public Node3D Target { get; set; }
    [Export] public NavigationAgent3D NavigationAgent { get; set; }
    [Export] public float DetectionRadius { get; set; } = 6;
    [Export] public float LoseRadius { get; set; } = 9;
    [Export] public float PatrolSpeed { get; set; } = 1.4f;
    [Export] public float ChaseSpeed { get; set; } = 3.4f;
    [Export] public float ArrivalDistance { get; set; } = 0.8f;
    public Etat Situation { get; private set; }
    public bool CibleCachee { get; private set; }

    /// <summary>
    /// Multijoueur : si renseigné, le chat choisit lui-même sa cible parmi les nœuds
    /// de ce groupe (la souris la plus proche, en priorité celles qu'il voit).
    /// </summary>
    [Export] public string GroupeCibles { get; set; } = "";
    private double _prochainChoixCible;

    // Propriétés répliquées vers les clients (le chat ne « pense » que sur le serveur).
    [Export] public int EtatReseau { get => (int)Situation; set { if (!IsMultiplayerAuthority()) Situation = (Etat)value; } }
    [Export] public bool CacheeReseau { get => CibleCachee; set { if (!IsMultiplayerAuthority()) CibleCachee = value; } }
    [Export] public string CibleReseau { get => IsInstanceValid(Target) ? Target.Name : ""; set => _nomCibleDistante = value; }
    private string _nomCibleDistante = "";
    /// <summary>Nom du nœud visé par le chat, valable sur tous les pairs.</summary>
    public string NomCible => IsMultiplayerAuthority() ? (IsInstanceValid(Target) ? Target.Name : "") : _nomCibleDistante;
    public float Speed { get; private set; }
    [Export] public float VitesseProche { get; set; } = 4.6f;

    [Export] public Node3D[] PointsPatrouille { get; set; } = System.Array.Empty<Node3D>();
    [Export] public float RetardPiste { get; set; } = 2.5f;
    private readonly Queue<(Vector3 Position, double Heure)> _piste = new();
    private Vector3? _dernierEchantillon;
    private double _horloge;
    private double _prochainEchantillon;
    private int _pointPatrouille;
    private Vector3 _positionControle;
    private double _tempsControle;
    private double _temps;
    [Export(PropertyHint.Range, "0,5,0.1")] public float AttenteDevantCachette { get; set; } = 1f;
    private Vector3 _seuil;
    private double _finAttente;
    private double _heureDerniereVue = double.NegativeInfinity;
    private Vector3 _derniereVue;
    private bool _destinationInitialisee;
    private Godot.Collections.Array<Node> _refuges;
    public override void _Ready() => _refuges = GetTree().GetNodesInGroup("refuges");
    public bool IsJumpRequested() => false;

    public Vector3 GetDirection(CharacterBody3D body, double delta)
    {
        if (NavigationServer3D.MapGetIterationId(NavigationAgent.GetNavigationMap()) == 0)
            return Vector3.Zero;
        _horloge += delta;
        if (GroupeCibles != "") ChoisirCible(body);
        var precedent = Situation;
        bool etaitCachee = CibleCachee;
        CibleCachee = false;
        bool visible = false;
        if (Target is CharacterBody3D souris)
        {
            Area3D cachette = null;
            foreach (Area3D refuge in _refuges)
                if (refuge.OverlapsBody(souris)) { cachette = refuge; break; }
            CibleCachee = cachette != null;

            bool enChasse = precedent == Etat.Alerte || precedent == Etat.Poursuite;
            float portee = enChasse ? LoseRadius : DetectionRadius;
            visible = !CibleCachee && body.GlobalPosition.DistanceTo(souris.GlobalPosition) <= portee && Voit(body, souris);
            if (CibleCachee)
            {
                _piste.Clear();
                _dernierEchantillon = null;
                _prochainEchantillon = 0;
                if (!etaitCachee)
                {
                    Situation = Etat.Patrouille;
                    var seuil = cachette.GetNodeOrNull<Marker3D>("Seuil");
                    if (seuil != null && _horloge - _heureDerniereVue <= 1 &&
                        DistanceAuSol(_derniereVue, seuil.GlobalPosition) <= 3)
                    {
                        _seuil = seuil.GlobalPosition;
                        Situation = Etat.ApprocheCachette;
                    }
                    _heureDerniereVue = double.NegativeInfinity;
                }
                float distanceSeuil = DistanceAuSol(body.GlobalPosition, _seuil);
                if (Situation == Etat.ApprocheCachette && distanceSeuil <= 0.18f)
                {
                    Situation = Etat.AttenteCachette;
                    _finAttente = _horloge + AttenteDevantCachette;
                    var visuel = body.GetNodeOrNull<Node3D>("Visuel");
                    if (visuel != null)
                    {
                        var directionTrou = body.ToLocal(cachette.GlobalPosition);
                        visuel.Rotation = new Vector3(0, Mathf.Atan2(directionTrou.X, directionTrou.Z), 0);
                    }
                }
                if (Situation == Etat.AttenteCachette)
                {
                    Speed = 0;
                    if (_horloge < _finAttente) return Vector3.Zero;
                    Situation = Etat.Patrouille;
                }
                if (Situation == Etat.ApprocheCachette && precedent == Situation &&
                    (EstBloque(body.GlobalPosition, delta) || (distanceSeuil > 1.5f && NavigationAgent.IsNavigationFinished())))
                    Situation = Etat.Patrouille;
            }
            else if (visible)
            {
                _piste.Clear();
                _heureDerniereVue = _horloge;
                _derniereVue = souris.GlobalPosition;
                _dernierEchantillon = _derniereVue;
                if (!enChasse)
                {
                    Situation = Etat.Alerte;
                    _temps = 0;
                }
                else if (Situation == Etat.Alerte && (_temps += delta) >= 2)
                    Situation = Etat.Poursuite;
            }
            else
            {
                // En perdant le contact visuel, repartir du dernier point vu.
                if (enChasse) _piste.Enqueue((_derniereVue, _horloge - RetardPiste));
                EnregistrerTrace(souris.GlobalPosition);
                Situation = TraceDisponible() ? Etat.Pistage : Etat.Patrouille;
            }
        }

        bool finTrajet = precedent == Situation && _destinationInitialisee &&
            (Situation == Etat.Patrouille || Situation == Etat.Pistage) &&
            (NavigationAgent.IsNavigationFinished() || EstBloque(body.GlobalPosition, delta));

        if (Situation == Etat.Pistage)
        {
            if (finTrajet) _piste.Dequeue();
            while (TraceDisponible() && DistanceAuSol(body.GlobalPosition, _piste.Peek().Position) <= ArrivalDistance)
                _piste.Dequeue();
            if (!TraceDisponible()) Situation = Etat.Patrouille;
        }
        else if (Situation == Etat.Patrouille && finTrajet && PointsPatrouille.Length > 0)
            _pointPatrouille = (_pointPatrouille + 1) % PointsPatrouille.Length;

        Vector3 destination;
        float vitesseVoulue = PatrolSpeed;
        if (Situation == Etat.Patrouille)
        {
            if (PointsPatrouille.Length == 0 || PointsPatrouille[_pointPatrouille] == null) return Vector3.Zero;
            destination = PointsPatrouille[_pointPatrouille].GlobalPosition;
        }
        else if (Situation == Etat.ApprocheCachette)
        {
            destination = _seuil;
            vitesseVoulue = ChaseSpeed;
        }
        else if (Situation == Etat.Pistage)
            destination = _piste.Peek().Position;
        else
        {
            destination = _derniereVue;
            float proximite = Mathf.Clamp(1f - DistanceAuSol(body.GlobalPosition, destination) / DetectionRadius, 0f, 1f);
            vitesseVoulue = Mathf.Lerp(ChaseSpeed, VitesseProche, proximite);
        }

        Speed = Mathf.MoveToward(Speed, vitesseVoulue, (float)delta * 3f);
        if (!_destinationInitialisee || NavigationAgent.TargetPosition.DistanceSquaredTo(destination) > 0.0025f || precedent != Situation)
        {
            NavigationAgent.TargetPosition = destination;
            _destinationInitialisee = true;
            _tempsControle = 0;
            _positionControle = body.GlobalPosition;
        }

        Vector3 direction = destination - body.GlobalPosition;
        direction.Y = 0;
        if ((visible || Situation == Etat.ApprocheCachette) && direction.LengthSquared() <= 2.25f) return direction.Normalized();
        if (NavigationAgent.IsNavigationFinished()) return Vector3.Zero;
        direction = NavigationAgent.GetNextPathPosition() - body.GlobalPosition;
        direction.Y = 0;
        return direction.Normalized();
    }

    /// <summary>
    /// Garde la cible actuelle pendant une chasse ; sinon prend la souris visible la plus
    /// proche, ou à défaut la plus proche tout court (le chat suit sa piste).
    /// </summary>
    private void ChoisirCible(CharacterBody3D body)
    {
        bool cibleValide = IsInstanceValid(Target) && Target.IsInGroup(GroupeCibles);
        bool enChasse = Situation is Etat.Alerte or Etat.Poursuite or Etat.ApprocheCachette or Etat.AttenteCachette;
        if (cibleValide && (enChasse || _horloge < _prochainChoixCible)) return;
        _prochainChoixCible = _horloge + 0.5;

        Node3D meilleure = null;
        float meilleurScore = float.MaxValue;
        foreach (Node noeud in GetTree().GetNodesInGroup(GroupeCibles))
        {
            if (noeud is not CharacterBody3D candidat) continue;
            float score = body.GlobalPosition.DistanceTo(candidat.GlobalPosition);
            bool cachee = false;
            foreach (Area3D refuge in _refuges)
                if (refuge.OverlapsBody(candidat)) { cachee = true; break; }
            if (cachee) score += 1000f;
            else if (score <= DetectionRadius && Voit(body, candidat)) score -= 100f;
            if (score < meilleurScore) { meilleurScore = score; meilleure = candidat; }
        }

        if (meilleure != Target)
        {
            // Nouvelle cible : on oublie la piste de l'ancienne.
            Target = meilleure;
            _piste.Clear();
            _dernierEchantillon = null;
            _prochainEchantillon = 0;
            _heureDerniereVue = double.NegativeInfinity;
            if (Situation != Etat.Patrouille) Situation = Etat.Patrouille;
        }
    }

    private void EnregistrerTrace(Vector3 position)
    {
        if (_horloge < _prochainEchantillon) return;
        _prochainEchantillon = _horloge + 0.4;
        if (_dernierEchantillon.HasValue && DistanceAuSol(_dernierEchantillon.Value, position) < 0.35f) return;
        if (_piste.Count >= 300) _piste.Dequeue();
        _piste.Enqueue((position, _horloge));
        _dernierEchantillon = position;
    }

    private bool TraceDisponible() => _piste.Count > 0 && _horloge - _piste.Peek().Heure >= RetardPiste;

    private static float DistanceAuSol(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    private bool EstBloque(Vector3 position, double delta)
    {
        _tempsControle += delta;
        if (_tempsControle < 1.25) return false;
        bool bloque = DistanceAuSol(position, _positionControle) < 0.15f;
        _positionControle = position;
        _tempsControle = 0;
        return bloque;
    }

    private bool Voit(CharacterBody3D chat, CharacterBody3D souris)
    {
        var rayon = PhysicsRayQueryParameters3D.Create(chat.GlobalPosition, souris.GlobalPosition);
        rayon.Exclude = new Godot.Collections.Array<Rid> { chat.GetRid() };
        var touche = GetWorld3D().DirectSpaceState.IntersectRay(rayon);
        return touche.Count > 0 && touche["collider"].AsGodotObject() == souris;
    }
}
