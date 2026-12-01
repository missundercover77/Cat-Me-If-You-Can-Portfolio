using Godot;
using System;

public partial class Stats : Node
{
	[Export] public int vie = 3;
	[Export] public float speed = 5f;
	// Called when the node enters the scene tree for the first time.
	public override void _Ready()
	{
	}

	// Called every frame. 'delta' is the elapsed time since the previous frame.
	public override void _Process(double delta)
	{
	}
	
	public void TakeDamage(){
		int result;
		result = vie - 1;
		if(result <= 0)
		{
			//TODO mort 
			return;
		}
		else
		{
			vie -= 1;
		}
	}
}
