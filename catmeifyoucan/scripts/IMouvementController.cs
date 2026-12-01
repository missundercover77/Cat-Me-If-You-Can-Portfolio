using Godot;

public interface IMouvementController
{
    float Speed {get;}
    Vector3 GetDirection(CharacterBody3D body, double delta);
    bool IsJumpRequested();
}