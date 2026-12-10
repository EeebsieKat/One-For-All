using System.Reflection;
using Godot;

public partial class Projectile : Area3D
{
    public Vector3 Direction = Vector3.Right;
    public float Speed = 200.0f;
    public float Damage = 1.0f;

    // Make it settable when spawning the projectile
    public Node3D Source { get; set; }

    [Export]
    public bool DestroyOnHit = true; // Determines if the projectile is destroyed on impact

    [Export]
    public bool Spin = false;

    [Export]
    public float SpinSpeed = 360.0f; // Degrees per second

    public override void _Ready()
    {
        if (!Spin)
            FaceMoveDirection();
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;

        if (Mathf.Abs(Speed) > 0.001f)
        {
            Position += Direction * Speed * dt;
        }

        if (Spin)
        {
            RotateY(Mathf.DegToRad(SpinSpeed) * dt);
        }
        else
        {
            FaceMoveDirection();
        }
    }

    private void FaceMoveDirection()
    {
        if (Direction.LengthSquared() <= 0.001f)
            return;

        Vector3 moveDir = Direction.Normalized() * (Speed < 0f ? -1f : 1f);
        Vector3 up = Mathf.Abs(moveDir.Dot(Vector3.Up)) > 0.999f
            ? Vector3.Forward
            : Vector3.Up;

        LookAt(GlobalPosition + moveDir, up);
    }

    private void _on_body_entered(Node3D body)
    {
        if (body == Source)
            return;

        if (body is Enemy enemy)
        {
            float finalDamage = Damage * GetSourceMightMultiplier();
            enemy.TakeDamage(finalDamage);

            Vector3 knockbackDir = Direction.LengthSquared() > 0.001f
                ? Direction.Normalized()
                : (enemy.GlobalPosition - GlobalPosition).Normalized();
            enemy.Knockback += knockbackDir * 10.0f;

            // Only destroy if the flag is set to true
            if (DestroyOnHit)
            {
                QueueFree();
            }
        }
    }

    private void _on_area_entered(Area3D area)
    {
        if (area == null)
            return;

        Node parent = area.GetParent();
        if (parent == Source)
            return;

        float finalDamage = Damage * GetSourceMightMultiplier();

        if (parent is Destructable destructable)
        {
            destructable.TakeDamage(finalDamage);
            if (DestroyOnHit)
            {
                QueueFree();
            }
            return;
        }

        if (parent != null && parent.HasMethod("TakeDamage"))
        {
            parent.Call("TakeDamage", finalDamage);
            if (DestroyOnHit)
            {
                QueueFree();
            }
        }
    }

    private float GetSourceMightMultiplier()
    {
        if (Source == null)
            return 1.0f;

        var type = Source.GetType();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        // Check for a "Might" property (e.g., public float Might { get; set; })
        var prop = type.GetProperty("Might", flags);
        if (prop != null && TryConvertToFloat(prop.GetValue(Source), out float propMight))
            return propMight;

        // Check for a "Might" field (e.g., public float Might = 1.5f;)
        var field = type.GetField("Might", flags);
        if (field != null && TryConvertToFloat(field.GetValue(Source), out float fieldMight))
            return fieldMight;

        return 1.0f;
    }

    private static bool TryConvertToFloat(object value, out float result)
    {
        result = 1.0f;
        if (value == null)
            return false;

        try
        {
            result = System.Convert.ToSingle(value);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void _on_screen_exited()
    {
        QueueFree();
    }
}