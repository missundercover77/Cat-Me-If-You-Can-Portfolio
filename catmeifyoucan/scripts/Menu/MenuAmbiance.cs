using Godot;

/// <summary>
/// Petite animation du fond de menu : les fromages tournent et flottent doucement,
/// chacun à son rythme, pendant que le chat fait sa ronde.
/// </summary>
public partial class MenuAmbiance : Node3D
{
    [Export] public Node3D Fromages { get; set; } = null!;

    private double _horloge;

    public override void _Process(double delta)
    {
        _horloge += delta;
        int i = 0;
        foreach (Node enfant in Fromages.GetChildren())
        {
            if (enfant is not Node3D fromage) continue;
            if (!fromage.HasMeta("y0")) fromage.SetMeta("y0", fromage.Position.Y);
            float t = (float)_horloge + i * 1.7f;
            fromage.Rotation = new Vector3(0, t * 0.9f, Mathf.Sin(t * 1.3f) * 0.12f);
            fromage.Position = fromage.Position with { Y = fromage.GetMeta("y0").AsSingle() + Mathf.Sin(t * 2f) * 0.08f };
            i++;
        }
    }
}
