using UnityEngine;

/// <summary>
/// A door on a HingeJoint (a physics constraint that only lets it rotate around one axis, between limits).
/// The door starts locked: its Rigidbody is kinematic, so physics cannot move it.
/// Unlocking it lets the hinge swing freely. SwingOpen also turns on the hinge's motor so it opens by itself.
/// </summary>
[RequireComponent(typeof(HingeJoint))]
public class HingedDoor : MonoBehaviour
{
    [Tooltip("Speed (degrees per second) the motor swings the door open.")]
    public float motorSpeed = 80f;
    [Tooltip("Strength of the motor.")]
    public float motorForce = 30f;

    Rigidbody body;
    HingeJoint hinge;

    /// <summary>How far the door is open, in degrees (0 = closed).</summary>
    public float Angle => hinge.angle;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        hinge = GetComponent<HingeJoint>();
        body.isKinematic = true;
    }

    /// <summary>Lets the door swing. Optionally nudges it open a little so the player can see it is free.</summary>
    public void Unlock(float nudgeDegreesPerSecond = 0f)
    {
        body.isKinematic = false;
        body.WakeUp();

        Vector3 hingeAxis = transform.TransformDirection(hinge.axis);
        body.angularVelocity = hingeAxis * (nudgeDegreesPerSecond * Mathf.Deg2Rad);
    }

    /// <summary>Unlocks the door and lets the hinge motor swing it all the way open.</summary>
    public void SwingOpen()
    {
        Unlock();

        JointMotor motor = hinge.motor;
        motor.targetVelocity = motorSpeed;
        motor.force = motorForce;
        hinge.motor = motor;
        hinge.useMotor = true;
    }
}
