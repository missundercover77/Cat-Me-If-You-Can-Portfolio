using System;
using Godot;

/// <summary>
/// Tanière de dépôt. Comme pour le fromage : le joueur local demande le dépôt,
/// le serveur valide et l'applique chez tout le monde (le score reste identique partout).
/// </summary>
public partial class Taniere : StaticBody3D
{
	[Export] public Area3D InteractionZone { get; set; } = null!;
	[Export] public Node3D ItemAnchor { get; set; } = null!;
	[Export] public bool DestroyOnDeposit { get; set; } = true;

	[ExportGroup("Audio")]
	[Export] private AudioCue? _depositSound;

	public int Score { get; private set; }
	/// <summary>(nouveau score, identifiant du joueur qui a déposé)</summary>
	public event Action<int, long>? ScoreChanged;

	private Souris? _nearbyPlayer;

	public override void _Ready()
	{
		InteractionZone.BodyEntered += OnBodyEntered;
		InteractionZone.BodyExited += OnBodyExited;
	}

	public override void _Process(double delta)
	{
		if (_nearbyPlayer == null) return;
		if (!IsInstanceValid(_nearbyPlayer)) { _nearbyPlayer = null; return; }
		if (_nearbyPlayer.HeldItem != null && !_nearbyPlayer.Attrapee &&
			(MancheLocale.Instance?.PeutBouger ?? true) && Input.IsActionJustPressed("action_interagir"))
		{
			RpcId(1, MethodName.DemanderDepot);
		}
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void DemanderDepot()
	{
		if (!Multiplayer.IsServer()) return;
		long demandeur = Multiplayer.GetRemoteSenderId();
		if (demandeur == 0) demandeur = Multiplayer.GetUniqueId();
		var souris = PartieReseau.Instance?.SourisDe(demandeur);
		if (souris == null || souris.HeldItem == null || souris.Attrapee) return;
		if (!InteractionZone.OverlapsBody(souris)) return;
		PartieReseau.Instance!.RpcPrets(this, MethodName.AppliquerDepot, demandeur);
	}

	[Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void AppliquerDepot(long peerId)
	{
		var souris = PartieReseau.Instance?.SourisDe(peerId);
		if (souris != null) DepositFromPlayer(souris, peerId);
	}

	private void DepositFromPlayer(Souris player, long peerId)
	{
		Fromage? item = player.ReleaseHeldItem();
		if (item == null) return;

		Score += item.PointsValue;

		if (player.EstLocale)
		{
			AudioManager.Instance?.PlaySfx(_depositSound);
		}

		ScoreChanged?.Invoke(Score, peerId);

		if (DestroyOnDeposit)
		{
			item.QueueFree();
		}
		else
		{
			if (item.GetParent() != null)
			{
				item.GetParent()!.RemoveChild(item);
			}

			ItemAnchor.AddChild(item);
			item.Position = Vector3.Zero;
			item.Visible = false;
		}
	}

	private void OnBodyEntered(Node3D body)
	{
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
