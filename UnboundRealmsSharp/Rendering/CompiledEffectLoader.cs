namespace UnboundRealmsSharp.Rendering;

public static class CompiledEffectLoader
{
	public const string RelativeDirectory = "Effects/MonoGameOGL/bin";

	public static byte[] LoadBytes(string name)
	{
		if (string.IsNullOrWhiteSpace(name))
			throw new ArgumentException("Effect name must be non-empty.", nameof(name));

		var path = Path.Combine(AppContext.BaseDirectory, RelativeDirectory, name + ".efb");
		if (!File.Exists(path))
		{
			throw new FileNotFoundException(
				$"Compiled effect '{name}' was not found at '{path}'. Run efscriptgen and mgfxc for Effects.",
				path);
		}

		return File.ReadAllBytes(path);
	}
}
