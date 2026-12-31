using UnityEngine;

namespace IronVeil.Phys
{
    /// <summary>
    /// The physics layer contract for the whole project. Layer indices match ProjectSettings so a
    /// scene, a prefab and a query cannot drift apart.
    ///
    /// Matrix (who collides with whom) is configured by ProjectSetup and documented here:
    ///   Environment   - static world geometry; collides with everything solid.
    ///   Player        - the CharacterController capsule; collides with Environment, MovingPlatform,
    ///                   Interactive. Never with Debris. TriggerZone is event-only: every collider on
    ///                   it is a trigger, so the pair stays enabled for OnTriggerEnter and nothing blocks.
    ///   Interactive   - pushable props, doors, breakables; collide with Environment, Player,
    ///                   Interactive, MovingPlatform, Debris.
    ///   TriggerZone   - query-only volumes; every collider is a trigger, so the layer reports events
    ///                   to Player and Interactive and can never block or push anything.
    ///   Debris        - bounded fragments; collide with Environment and Interactive only, so a
    ///                   burst of debris can never shove the player.
    ///   MovingPlatform- kinematic platforms; collide with Player, Interactive, Environment.
    /// </summary>
    public static class PhysicsLayers
    {
        public const int Environment = 8;
        public const int Player = 9;
        public const int Interactive = 10;
        public const int TriggerZone = 11;
        public const int Debris = 12;
        public const int MovingPlatform = 13;

        public static readonly string[] Names =
        {
            "Environment", "Player", "Interactive", "TriggerZone", "Debris", "MovingPlatform"
        };

        public static readonly int[] Indices =
        {
            Environment, Player, Interactive, TriggerZone, Debris, MovingPlatform
        };

        /// <summary>Everything a player capsule may stand on or bump into.</summary>
        public static LayerMask GroundAndBlocking =>
            (1 << Environment) | (1 << MovingPlatform) | (1 << Interactive);

        /// <summary>What a prop rests on and can be pushed against.</summary>
        public static LayerMask PropSurfaces =>
            (1 << Environment) | (1 << MovingPlatform) | (1 << Interactive) | (1 << Player);

        public static int MaskOf(params int[] layers)
        {
            int mask = 0;
            foreach (int layer in layers)
            {
                mask |= 1 << layer;
            }

            return mask;
        }
    }
}
