using IslandEditor.Core.Games;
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

// Vertex input signatures (DXBC ISGN), one row per element.
foreach (FxoShader shader in effect.Shaders)
{
    if (shader.Dxbc is not { Length: > 0 } bytes)
    {
        continue;
    }
    foreach (DxbcShader.InputElement input in DxbcShader.ReadInputs(bytes))
    {
        Console.WriteLine($"input\t{shader.EntryPoint}\t{input.Semantic}\t{input.Index}\t{input.ComponentType}\t0x{input.Mask:x2}\treg{input.Register}");
    }
    foreach (DxbcShader.OutputElement output in DxbcShader.ReadOutputs(bytes))
    {
        Console.WriteLine($"output\t{shader.EntryPoint}\t{output.Semantic}\t{output.Index}\t{output.ComponentType}\t0x{output.Mask:x2}\treg{output.Register}");
    }
}

// RDEF resource bindings (kind, register, space, name) and cbuffer layouts, per entry point.
foreach (FxoShader shader in effect.Shaders)
{
    if (shader.Dxbc is not { Length: > 0 } bytes)
    {
        continue;
    }

    (IReadOnlyList<DxbcShader.ConstantBuffer> buffers, IReadOnlyList<DxbcShader.Binding> bindings) = DxbcShader.ReadBindings(bytes);
    foreach (DxbcShader.Binding binding in bindings)
    {
        Console.WriteLine($"bind\t{shader.EntryPoint}\t{binding.Kind}\t{binding.BindPoint}\t{binding.BindCount}\t{binding.Space}\t{binding.Name}");
    }

    foreach (DxbcShader.ConstantBuffer buffer in buffers)
    {
        Console.WriteLine($"cbuffer\t{shader.EntryPoint}\t{buffer.Name}\t{buffer.Size}");
        foreach (DxbcShader.Variable variable in buffer.Variables ?? [])
        {
            Console.WriteLine($"var\t{shader.EntryPoint}\t{buffer.Name}\t{variable.Name}\t{variable.Offset}\t{variable.Size}");
        }
    }
}

// Technique root signatures: the parameter list a PSO is created from, and the pass/stage/state
// block names that select the bytecode (the ocean's does not carry a vertex-format string, so the
// layout has to come from the ISGN dump above).
FxoDocument document = FxoDocument.Read(data, GameProfiles.Anno1800.FileDb, args[0]);
foreach (FxoTechnique technique in document.Techniques)
{
    Console.WriteLine($"technique\t{technique.Name}\ttopology={technique.Topology}\troot={technique.RootSignatureName}\tlayout={(technique.VertexLayout?.Name ?? "-")}");
    if (technique.VertexLayout is { } vertexLayout)
    {
        foreach (KeyValuePair<string, byte[]> field in vertexLayout.Raw)
        {
            Console.WriteLine($"layoutraw\t{technique.Name}\t{field.Key}\t{Convert.ToHexString(field.Value)}");
        }
    }
    if (technique.RootSignature is { } root && root.TryGetValue("RootFlags", out byte[]? flags))
    {
        Console.WriteLine($"rootflags\t{technique.Name}\t{Convert.ToHexString(flags)}");
    }
    for (int p = 0; p < technique.Parameters.Count; p++)
    {
        FxoRootParameter parameter = technique.Parameters[p];
        Console.WriteLine($"param\t{technique.Name}\t{p}\ttype={parameter.Type}\tvis={parameter.Visibility}\tranges={parameter.RangeCount}/{parameter.RangeBytes}");
        foreach (FxoDescriptorRange range in parameter.Ranges)
        {
            Console.WriteLine($"range\t{technique.Name}\t{p}\ttype={range.Type}\tcount={range.Count}\tbase={range.BaseRegister}\tspace={range.Space}\toffset={range.OffsetInTable}");
        }
        foreach (KeyValuePair<string, byte[]> field in parameter.Raw.Where(pair => pair.Key is "Register" or "Space" or "NumDwords"))
        {
            Console.WriteLine($"rootfield\t{technique.Name}\t{p}\t{field.Key}\t{BitConverter.ToUInt32(field.Value, 0)}");
        }
    }
    foreach (FxoPass pass in technique.Passes)
    {
        Console.WriteLine($"pass\t{technique.Name}\t{pass.Name}\tvs={pass.VertexShader}\tps={pass.PixelShader}\tcs={pass.ComputeShader}\tstates={string.Join(",", pass.StateBlocks)}");
    }
}

foreach (FxoSampler sampler in document.Samplers)
{
    Console.WriteLine($"sampler\t{sampler.Name}\toffset={sampler.TableOffset}\t{string.Join(" ", sampler.States.Select(state => $"{state.Type}:{state.Value}"))}");
}

foreach ((string block, IReadOnlyList<(uint Type, uint Value)> records) in document.RenderStates)
{
    Console.WriteLine($"state\t{block}\t{string.Join(" ", records.Select(record => $"{record.Type}:{record.Value}"))}");
}
