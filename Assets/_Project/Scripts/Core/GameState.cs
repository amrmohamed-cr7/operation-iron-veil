namespace IronVeil.Core
{
    /// <summary>
    /// Authoritative high-level game state. Every system that gates player behaviour
    /// consults this value instead of guessing whether gameplay is active.
    /// </summary>
    public enum GameState
    {
        Booting = 0,
        Playing = 1,
        Paused = 2
    }
}
