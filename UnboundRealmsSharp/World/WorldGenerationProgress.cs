namespace UnboundRealmsSharp.World;

/// <summary>
/// One progress update emitted by <see cref="WorldGenerator.Generate"/>.
/// </summary>
/// <param name="Stage">Human-readable name of the generation pass that is starting.</param>
/// <param name="Step">One-based index of the current pass.</param>
/// <param name="TotalSteps">Total number of generation passes.</param>
public readonly record struct WorldGenerationProgress(string Stage, int Step, int TotalSteps)
{
	/// <summary>Completion fraction in the range 0..1.</summary>
	public float Fraction => TotalSteps > 0 ? Math.Clamp(Step / (float)TotalSteps, 0f, 1f) : 0f;
}
