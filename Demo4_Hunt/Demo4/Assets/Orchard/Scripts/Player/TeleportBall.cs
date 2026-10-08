using UnityEngine;

/// <summary>
/// The glowing teleport ball. While held it grows in the hand; once thrown it is a normal physics ball
/// that bounces off hedges, closed gates, windows and furniture.
/// The first time it touches the ground, the player teleports there, as long as there is room to stand.
/// It fizzles out instead if it comes to rest somewhere else, falls out of the world, or flies too long.
/// </summary>
public class TeleportBall : MonoBehaviour
{
    public const float Diameter = 0.1f;
    const float GrowSeconds = 0.2f;
    const float MaxFlightSeconds = 6f;
    const float RestSpeed = 0.15f;

    static PhysicsMaterial bouncy;
    static Material glow, trail;

    Rigidbody body;
    Transform palm;
    float formedAt, thrownAt, slowSince;
    bool thrown, finished;

    /// <summary>Makes a new ball in the given hand.</summary>
    public static TeleportBall Form(Transform palm)
    {
        glow ??= Palette.Unlit(new Color(1f, 0.85f, 0.35f));
        trail ??= Palette.Transparent(Color.white, null, false, 3000);
        if (bouncy == null)
            bouncy = new PhysicsMaterial("Bouncy") { bounciness = 0.55f, dynamicFriction = 0.3f, staticFriction = 0.3f, bounceCombine = PhysicsMaterialCombine.Maximum };

        GameObject go = Shapes.Sphere("Teleport Ball", null, palm.position, Vector3.one * Diameter, glow);
        go.layer = Layers.Ball;

        var collider = go.AddComponent<SphereCollider>();
        collider.radius = 0.5f;
        collider.sharedMaterial = bouncy;

        var body = go.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.mass = 0.1f;
        body.linearDamping = 0.05f;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        body.interpolation = RigidbodyInterpolation.Interpolate;

        var trailRenderer = go.AddComponent<TrailRenderer>();
        trailRenderer.sharedMaterial = trail;
        trailRenderer.time = 0.35f;
        trailRenderer.startWidth = Diameter * 0.8f;
        trailRenderer.endWidth = 0f;
        trailRenderer.startColor = new Color(1f, 0.9f, 0.5f, 0.8f);
        trailRenderer.endColor = new Color(1f, 0.6f, 0.2f, 0f);
        trailRenderer.emitting = false;

        var ball = go.AddComponent<TeleportBall>();
        ball.body = body;
        ball.palm = palm;
        ball.formedAt = Time.time;
        go.transform.localScale = Vector3.one * Diameter * 0.05f; // starts tiny (not zero, which physics dislikes)
        Sounds.Play(Sounds.BallForm, palm.position, 0.5f);
        return ball;
    }

    void Update()
    {
        if (!thrown)
        {
            // Held: grow to full size and stay in the palm.
            float grown = Mathf.Lerp(0.05f, 1f, (Time.time - formedAt) / GrowSeconds);
            transform.localScale = Vector3.one * Diameter * grown;
            transform.position = palm.position;
            return;
        }

        if (finished)
            return;

        if (transform.position.y < -1f || Time.time - thrownAt > MaxFlightSeconds)
        {
            Fizzle("The ball got lost");
            return;
        }

        // Stopped somewhere that is not the ground (on a bench, a statue...)?
        if (body.linearVelocity.magnitude < RestSpeed)
        {
            if (Time.time - slowSince > 0.5f)
                Fizzle("The ball must land on the ground");
        }
        else
        {
            slowSince = Time.time;
        }
    }

    public void Throw(Vector3 velocity)
    {
        thrown = true;
        thrownAt = slowSince = Time.time;
        transform.localScale = Vector3.one * Diameter;
        body.isKinematic = false;
        body.linearVelocity = velocity;
        GetComponent<TrailRenderer>().emitting = true;
        Sounds.Play(Sounds.Throw, transform.position, Mathf.Clamp01(velocity.magnitude / 8f));
    }

    void OnCollisionEnter(Collision collision)
    {
        if (!thrown || finished)
            return;

        if (collision.gameObject.layer == Layers.Ground)
        {
            Land(collision.GetContact(0).point);
            return;
        }

        float hardness = Mathf.Clamp01(collision.relativeVelocity.magnitude / 8f);
        if (hardness > 0.05f)
            Sounds.Play(Sounds.Bounce, transform.position, hardness);
    }

    void Land(Vector3 point)
    {
        if (PlayerRig.Instance.FindStandingSpot(point, out Vector3 spot))
        {
            finished = true;
            Sounds.Play(Sounds.BallLand, point, 0.6f);
            PlayerRig.Instance.Teleport(spot);
            Destroy(gameObject);
        }
        else
        {
            Fizzle("There is no room to stand there");
        }
    }

    /// <summary>Removes the ball without teleporting. "message" (if any) tells the player why.</summary>
    public void Fizzle(string message)
    {
        if (finished)
            return;
        finished = true;
        if (thrown)
            Sounds.Play(Sounds.Fizzle, transform.position, 0.6f);
        if (message != null)
            Hud.Instance.ShowMessage(message, 1.5f);
        Destroy(gameObject);
    }
}
