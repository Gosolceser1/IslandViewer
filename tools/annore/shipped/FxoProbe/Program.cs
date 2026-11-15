using IslandEditor.Formats.Effects;

// Dumps one extracted .fxo container with the project's own parser.
//
//   FxoProbe <file.fxo>
//
// Output (tab separated):
//   define <name> <value>      in record order
//   entry  <entry point>       in blob order
byte[] data = File.ReadAllBytes(args[0]);
FxoEffectFile effect = FxoEffect.Read(data);
foreach (KeyValuePair<string, string> define in effect.Defines)
{
    Console.WriteLine($"define\t{define.Key}\t{define.Value}");
}

foreach (FxoShader shader in effect.Shaders)
{
    Console.WriteLine($"entry\t{shader.EntryPoint}\t{(shader.Dxbc?.Length ?? 0)}");
}
