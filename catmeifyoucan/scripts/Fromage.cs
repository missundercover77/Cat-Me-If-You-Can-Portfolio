using Godot;
using System;

/// <summary>
/// Fromage à ramasser. Le joueur local demande au serveur de le prendre (RPC) ;
/// le serveur vérifie la demande puis l'applique chez tout le monde.
/// </summary>
public partial class Fromage : Node3D
{
	private const float PorteeMax = 2.5f;

	[Export] public Area3D PickupZone { get; set; } = null!;
	[Export] public int PointsValue { get; set; } = 1;

	/// <summary>Souris qui porte ce fromage (null s'il est posé).</summary>
	public Souris? Porteur { get; private set; }

	private Souris? _nearbyPlayer;
	private Node? _parentOrigine;
	private Transform3D _transformOrigine;

	public override void _Ready()
	{
		_parentOrigine = GetParent();
		_transformOrigine = Transform;
		PickupZone.BodyEntered += OnBodyEntered;
		PickupZone.BodyExited += OnBodyExited;
	}

	public override void _Process(double delta)
	{
		if (_nearbyPlayer == null || Porteur != null) return;
		if (!IsInstanceValid(_nearbyPlayer)) { _nearbyPlayer = null; return; }
		if (_nearbyPlayer.CanHoldItem && (MancheLocale.Instance?.PeutBouger ?? true) &&
			Input.IsActionJustPressed("action_interagir"))
		{
			RpcId(1, MethodName.DemanderRamassage);
		}
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void DemanderRamassage()
	{
		if (!Multiplayer.IsServer() || Porteur != null) return;
		long demandeur = Multiplayer.GetRemoteSenderId();
		if (demandeur == 0) demandeur = Multiplayer.GetUniqueId();
		var souris = PartieReseau.Instance?.SourisDe(demandeur);
		if (souris == null || !souris.CanHoldItem) return;
		if (souris.GlobalPosition.DistanceTo(GlobalPosition) > PorteeMax) return;
		PartieReseau.Instance!.RpcPrets(this, MethodName.AppliquerRamassage, demandeur);
	}

	[Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void AppliquerRamassage(long peerId)
	{
		var souris = PartieReseau.Instance?.SourisDe(peerId);
		if (souris == null || Porteur != null) return;
		if (souris.HoldItem(this))
		{
			Porteur = souris;
			_nearbyPlayer = null;
		}
	}

	/// <summary>Remet le fromage à sa place de départ (souris attrapée ou partie).</summary>
	public void Reinitialiser()
	{
		Porteur = null;
		if (_parentOrigine == null || !IsInstanceValid(_parentOrigine)) return;
		GetParent()?.RemoveChild(this);
		_parentOrigine.AddChild(this);
		Transform = _transformOrigine;
	}

	private void OnBodyEntered(Node3D body)
	{
		// Seule la souris de CE joueur peut déclencher une demande.
		if (body is Souris player && player.EstLocale)
		{
			_nearbyPlayer = player;
		}
	}

	private void OnBodyExited(Node3D body)
	{
		if (body == _nearbyPlayer)
		{
			_nearbyPlayer = null;
		}
	}
}
