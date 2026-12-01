using Godot;
using System;

public partial class ScriptminimapCamera : Camera3D
{
	[Export] private Node3D _target;
	/// <summary>Décalage utilisé quand la cible est donnée en cours de partie.</summary>
	[Export] public Vector3 Decalage { get; set; } = new(0f, 7.7f, 0f);
	private Vector3 _offset;

	public override void _Ready()
	{
		_offset = Decalage;
		if (_target != null)
			_offset = GlobalPosition - _target.GlobalPosition;
		// En multijoueur, la souris locale n'existe qu'après son apparition.
		if (PartieReseau.Instance != null)
			PartieReseau.Instance.SourisLocaleApparue += DefinirCible;
	}

	public override void _ExitTree()
	{
		if (PartieReseau.Instance != null)
			PartieReseau.Instance.SourisLocaleApparue -= DefinirCible;
	}

	public void DefinirCible(Node3D cible)
	{
		_target = cible;
		_offset = Decalage;
	}

	public override void _Process(double delta)
	{
		if (_target == null || !IsInstanceValid(_target)) return;
		GlobalPosition = _target.GlobalPosition + _offset;
	}
}
