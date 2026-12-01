using Godot;
using System.Collections.Generic;

/// <summary>
/// Menu principal : héberger une partie, ou en rejoindre une en tapant l'IP de l'hôte.
/// Ensuite, un salon montre l'IP à partager et la liste des souris connectées ;
/// l'hôte lance la partie quand tout le monde est là.
/// </summary>
public partial class MenuPrincipal : Control
{
    private const string FichierConfig = "user://reseau.cfg";
    private const double DelaiConnexion = 10;

    [Export] public LineEdit AddressInput { get; set; } = null!;
    [Export] public Label StatusLabel { get; set; } = null!;
    [Export] public Button HostButton { get; set; } = null!;
    [Export] public Button JoinButton { get; set; } = null!;
    [Export] public Button QuitButton { get; set; } = null!;
    [Export] public Control Accueil { get; set; } = null!;
    [Export] public Control Salon { get; set; } = null!;
    [Export] public Label TitreSalon { get; set; } = null!;
    [Export] public Label IpSalon { get; set; } = null!;
    [Export] public Label NoteIp { get; set; } = null!;
    [Export] public Button CopierButton { get; set; } = null!;
    [Export] public VBoxContainer ListeJoueurs { get; set; } = null!;
    [Export] public Button LancerButton { get; set; } = null!;
    [Export] public Button QuitterSalonButton { get; set; } = null!;
    [Export] public Label StatutSalon { get; set; } = null!;
    [Export] public Label Titre { get; set; } = null!;
    [Export] public Label Astuce { get; set; } = null!;
    [Export] public Control Panneau { get; set; } = null!;

    private static readonly string[] Astuces =
    {
        "Astuce : Maj pour marcher… le chat entend moins bien les petits pas.",
        "Astuce : les trous dans les murs sont des abris. Le chat attendra devant, un moment.",
        "Astuce : le chat suit ta piste quelques secondes après t’avoir perdu de vue.",
        "Astuce : à plusieurs, l’un fait diversion pendant que les autres chipent le fromage !",
        "Astuce : la tanière au contour doré est le seul endroit où déposer le fromage.",
        "Astuce : si tu te fais croquer, ton fromage retourne à sa place.",
    };

    private NetworkManager _reseau = null!;
    private double _connexionDepuis = -1;
    private int _astuce;
    private double _horloge;

    public override void _Ready()
    {
        _reseau = NetworkManager.Instance;
        Input.MouseMode = Input.MouseModeEnum.Visible;

        _reseau.ConnectionSucceeded += SurConnexionReussie;
        _reseau.ConnectionFailed += SurConnexionEchouee;
        _reseau.ServerLeft += SurDepartHote;
        _reseau.JoueursChanged += RafraichirSalon;

        HostButton.Pressed += SurHeberger;
        JoinButton.Pressed += SurRejoindre;
        QuitButton.Pressed += () => GetTree().Quit();
        LancerButton.Pressed += () => _reseau.LancerPartie();
        QuitterSalonButton.Pressed += QuitterSalon;
        CopierButton.Pressed += CopierIp;
        AddressInput.TextSubmitted += _ => SurRejoindre();

        var config = new ConfigFile();
        AddressInput.Text = config.Load(FichierConfig) == Error.Ok
            ? config.GetValue("reseau", "derniere_ip", "127.0.0.1").AsString()
            : "127.0.0.1";

        StatusLabel.Text = _reseau.MessageMenu;
        _reseau.MessageMenu = "";
        AfficherAccueil();
        // Différé : les positions des contrôles ne sont connues qu'après la mise en page.
        Callable.From(Animer).CallDeferred();
        HostButton.GrabFocus();
    }

    public override void _ExitTree()
    {
        _reseau.ConnectionSucceeded -= SurConnexionReussie;
        _reseau.ConnectionFailed -= SurConnexionEchouee;
        _reseau.ServerLeft -= SurDepartHote;
        _reseau.JoueursChanged -= RafraichirSalon;
    }

    public override void _Process(double delta)
    {
        _horloge += delta;
        // Le titre « respire » et se dandine un peu.
        Titre.Rotation = Mathf.Sin((float)_horloge * 1.6f) * 0.035f;
        float s = 1f + Mathf.Sin((float)_horloge * 2.3f) * 0.025f;
        Titre.Scale = new Vector2(s, s);

        if (_connexionDepuis >= 0 && _horloge - _connexionDepuis > DelaiConnexion)
        {
            _reseau.Fermer();
            FinConnexion($"Aucune réponse de {AddressInput.Text.Trim()}. Vérifie l’IP, et que l’hôte a bien cliqué sur « Héberger » (port {NetworkManager.Port}).");
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("ui_cancel") && Salon.Visible)
        {
            QuitterSalon();
            GetViewport().SetInputAsHandled();
        }
    }

    // ---------------------------------------------------------------- Actions

    private void SurHeberger()
    {
        Error erreur = _reseau.Host();
        if (erreur != Error.Ok)
        {
            Secouer(Panneau);
            StatusLabel.Text = erreur == Error.CantCreate
                ? $"Impossible d’héberger : le port {NetworkManager.Port} est peut-être déjà utilisé."
                : $"Impossible d’héberger ({erreur}).";
            return;
        }
        AfficherSalon(hote: true);
    }

    private void SurRejoindre()
    {
        if (_connexionDepuis >= 0)
        {
            // Le bouton sert d'« Annuler » pendant la connexion.
            _reseau.Fermer();
            FinConnexion("Connexion annulée.");
            return;
        }

        string adresse = AddressInput.Text.Trim();
        if (adresse == "")
        {
            Secouer(AddressInput);
            StatusLabel.Text = "Entre l’adresse IP de l’hôte (elle s’affiche dans son salon).";
            return;
        }

        Error erreur = _reseau.Join(adresse);
        if (erreur != Error.Ok)
        {
            Secouer(AddressInput);
            StatusLabel.Text = $"Adresse invalide : « {adresse} ».";
            return;
        }

        var config = new ConfigFile();
        config.Load(FichierConfig);
        config.SetValue("reseau", "derniere_ip", adresse);
        config.Save(FichierConfig);

        _connexionDepuis = _horloge;
        StatusLabel.Text = $"Connexion à {adresse}…";
        JoinButton.Text = "Annuler";
        HostButton.Disabled = true;
        AddressInput.Editable = false;
    }

    private void QuitterSalon()
    {
        _reseau.Fermer();
        AfficherAccueil();
        StatusLabel.Text = "";
    }

    private void CopierIp()
    {
        DisplayServer.ClipboardSet(IpSalon.Text);
        CopierButton.Text = "Copiée !";
        GetTree().CreateTimer(1.5).Timeout += () => { if (IsInstanceValid(CopierButton)) CopierButton.Text = "Copier l’IP"; };
    }

    // ---------------------------------------------------------------- Signaux réseau

    private void SurConnexionReussie()
    {
        FinConnexion("");
        AfficherSalon(hote: false);
    }

    private void SurConnexionEchouee() =>
        FinConnexion($"Connexion à {AddressInput.Text.Trim()} impossible. Vérifie l’IP et le pare-feu de l’hôte.");

    private void SurDepartHote()
    {
        if (!Salon.Visible) return;
        AfficherAccueil();
        StatusLabel.Text = "L’hôte a fermé le salon.";
    }

    private void FinConnexion(string message)
    {
        _connexionDepuis = -1;
        JoinButton.Text = "Rejoindre";
        HostButton.Disabled = false;
        AddressInput.Editable = true;
        StatusLabel.Text = message;
        if (message != "") Secouer(Panneau);
    }

    // ---------------------------------------------------------------- Écrans

    private void AfficherAccueil()
    {
        Salon.Hide();
        Accueil.Show();
        Apparaitre(Accueil);
    }

    private void AfficherSalon(bool hote)
    {
        Accueil.Hide();
        Salon.Show();
        Apparaitre(Salon);
        TitreSalon.Text = hote ? "Ton salon" : "Salon de l’hôte";
        IpSalon.Text = _reseau.AdresseHote;
        if (hote)
        {
            List<string> autres = NetworkManager.GetLocalIPv4s();
            autres.Remove(_reseau.AdresseHote);
            NoteIp.Text = $"Donne cette IP à tes amis (port {NetworkManager.Port}).";
            if (autres.Count > 0) NoteIp.Text += $"\nAutres adresses : {string.Join(", ", autres)}";
        }
        else
        {
            NoteIp.Text = $"Connecté à l’hôte (port {NetworkManager.Port}).";
        }
        LancerButton.Visible = hote;
        StatutSalon.Text = hote
            ? "Lance la partie quand tout le monde est là."
            : "En attente que l’hôte lance la partie…";
        RafraichirSalon();
        (hote ? LancerButton : QuitterSalonButton).GrabFocus();
    }

    private void RafraichirSalon()
    {
        if (!Salon.Visible || !_reseau.EnLigne) return;
        foreach (Node enfant in ListeJoueurs.GetChildren()) enfant.QueueFree();

        long moi = Multiplayer.GetUniqueId();
        var joueurs = _reseau.Joueurs();
        foreach (long id in joueurs)
        {
            int numero = _reseau.NumeroJoueur(id);
            string nom = $"Souris {numero}";
            if (id == 1) nom += "  (hôte)";
            if (id == moi) nom += "  — toi";
            var ligne = new Label { Text = "•  " + nom };
            ligne.AddThemeFontSizeOverride("font_size", 19);
            ListeJoueurs.AddChild(ligne);
        }
        LancerButton.Text = joueurs.Count > 1 ? $"Lancer la partie ({joueurs.Count} souris)" : "Lancer la partie (solo)";
    }

    // ---------------------------------------------------------------- Petites animations

    private void Animer()
    {
        Titre.PivotOffset = Titre.Size / 2;
        // Astuces qui défilent en fondu.
        Astuce.Text = Astuces[0];
        var minuterie = new Timer { WaitTime = 5.5, Autostart = true };
        AddChild(minuterie);
        minuterie.Timeout += () =>
        {
            var t = CreateTween();
            t.TweenProperty(Astuce, "modulate:a", 0f, 0.3);
            t.TweenCallback(Callable.From(() => Astuce.Text = Astuces[_astuce = (_astuce + 1) % Astuces.Length]));
            t.TweenProperty(Astuce, "modulate:a", 1f, 0.3);
        };

        // Les boutons gonflent au survol.
        foreach (Node noeud in FindChildren("*", "Button", true, false))
        {
            var bouton = (Button)noeud;
            bouton.Resized += () => bouton.PivotOffset = bouton.Size / 2;
            bouton.MouseEntered += () => Gonfler(bouton, 1.06f);
            bouton.MouseExited += () => Gonfler(bouton, 1f);
            bouton.FocusEntered += () => Gonfler(bouton, 1.04f);
            bouton.FocusExited += () => Gonfler(bouton, 1f);
        }

        // Entrée du panneau en glissant.
        Panneau.Modulate = new Color(1, 1, 1, 0);
        var entree = CreateTween().SetParallel();
        entree.TweenProperty(Panneau, "modulate:a", 1f, 0.6).SetDelay(0.4);
        entree.TweenProperty(Panneau, "position:x", Panneau.Position.X, 0.7).From(Panneau.Position.X - 80).SetDelay(0.4)
            .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }

    private static void Gonfler(Control c, float echelle) =>
        c.CreateTween().TweenProperty(c, "scale", new Vector2(echelle, echelle), 0.12).SetTrans(Tween.TransitionType.Sine);

    private void Apparaitre(Control c)
    {
        c.Modulate = new Color(1, 1, 1, 0);
        CreateTween().TweenProperty(c, "modulate:a", 1f, 0.25);
    }

    private void Secouer(Control c)
    {
        float x = c.Position.X;
        var t = CreateTween();
        for (int i = 0; i < 3; i++)
        {
            t.TweenProperty(c, "position:x", x + 10, 0.04);
            t.TweenProperty(c, "position:x", x - 10, 0.04);
        }
        t.TweenProperty(c, "position:x", x, 0.04);
    }
}
