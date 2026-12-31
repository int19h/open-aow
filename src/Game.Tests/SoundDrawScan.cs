using System.Collections.Frozen;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace Aow.Game.Tests;

/// <summary>
/// Reads the IL of the product assemblies and finds, per source method, the random draws and the
/// sound plays it calls (issue 417). A lambda, a local function and an iterator or async body count
/// as part of the method that holds them in source. The scan sees calls the method makes itself:
/// a draw inside a callee that returns a sample or a delay is outside its reach.
/// </summary>
internal static class SoundDrawScan
{
    /// <summary>The assemblies built from the product source folders.</summary>
    public static readonly IReadOnlyList<string> ProductAssemblies =
        ["Aow.Rtl", "Aow.Formats", "Aow.Graphics", "Aow.Platform", "Aow.Game", "Aow.Headless", "OpenAoW", "aowconv"];

    private const string AudioNamespace = "Aow.Game.Audio";

    private static readonly FrozenSet<string> s_platformAudioTypes = FrozenSet.Create(StringComparer.Ordinal, "AudioMixer", "SdlSoundSystem");

    private static readonly FrozenDictionary<short, OperandType> s_operandTypes = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(field => (OpCode)field.GetValue(null)!)
        .ToFrozenDictionary(opCode => opCode.Value, opCode => opCode.OperandType);

    /// <summary>
    /// A call a method makes: the declaring type's namespace, name and full name, the member's name,
    /// and whether the receiver's own override runs. The compiler names the type that declares a
    /// virtual method first, so only <paramref name="IsVirtual"/> tells <c>base.Dispose()</c> from
    /// <c>child.Dispose()</c>.
    /// </summary>
    public readonly record struct Callee(string Namespace, string TypeName, string FullTypeName, string Name, bool IsVirtual)
    {
        public override string ToString() => $"{TypeName}.{Name}";
    }

    /// <summary>
    /// The calls of one source method, named <c>Type.Method</c>. Types of one name in different
    /// places have an entry each, with the full name in <paramref name="FullTypeName"/>.
    /// </summary>
    public sealed record MethodCalls(string FullTypeName, string Site, IReadOnlyList<Callee> Callees);

    /// <summary>
    /// A random draw from the game's generators: any member named <c>Random</c> or
    /// <c>Randomize</c> on any receiver, the draws and the seed setter of
    /// <see cref="DelphiRandomGenerator"/>, and <see cref="Random"/>.
    /// The sound generator's own pick is not a draw here.
    /// </summary>
    public static bool IsDraw(Callee callee) => callee switch
    {
        { TypeName: "SoundRandom" } => false,
        { Name: "Random" or "Randomize" } => true,
        { TypeName: "DelphiRandomGenerator", Name: "Next" or "NextDouble" or "set_Seed" } => true,
        { Namespace: "System", TypeName: "Random" } => callee.Name != ".ctor",
        _ => false,
    };

    /// <summary>The sound generator's pick.</summary>
    public static bool IsPick(Callee callee) => callee is { Namespace: AudioNamespace, TypeName: "SoundRandom", Name: "Pick" };

    /// <summary>A member that plays a sound itself: a <c>Play</c> member of an audio type.</summary>
    public static bool IsAudioPlay(Callee callee) => callee.Name.StartsWith("Play", comparisonType: StringComparison.Ordinal)
        && (callee.Namespace == AudioNamespace || (callee.Namespace == "Aow.Platform" && s_platformAudioTypes.Contains(callee.TypeName)));

    /// <summary>
    /// The calls of every source method of the named assemblies in <paramref name="directory"/>,
    /// with the sound play wrappers: the names of the product's <c>Play</c> members, other than
    /// a bare <c>Play</c>, that play a sound themselves (such as <c>PlaySfx</c>,
    /// <c>PlayLoggedSfx</c> and <c>PlayMoveSfx</c>). A call to a member of such a name counts as
    /// a sound play on any receiver.
    /// </summary>
    public static (IReadOnlyList<MethodCalls> Methods, IReadOnlySet<string> Wrappers) Read(string directory, IEnumerable<string> assemblies)
    {
        Dictionary<(string FullTypeName, string Site), List<Callee>> calls = [];
        HashSet<string> wrappers = [];
        foreach (string name in assemblies)
        {
            string path = Path.Combine(directory, name + ".dll");
            using FileStream stream = File.OpenRead(path);
            using PEReader peReader = new(stream);
            MetadataReader reader = peReader.GetMetadataReader();
            foreach (MethodDefinitionHandle handle in reader.MethodDefinitions)
            {
                MethodDefinition method = reader.GetMethodDefinition(handle);
                if (method.RelativeVirtualAddress == 0)
                {
                    continue;
                }

                List<Callee> callees = Callees(reader, body: peReader.GetMethodBody(method.RelativeVirtualAddress));
                string methodName = reader.GetString(method.Name);
                if (methodName.StartsWith("Play", comparisonType: StringComparison.Ordinal) && methodName != "Play" && callees.Any(IsAudioPlay))
                {
                    _ = wrappers.Add(methodName);
                }

                (string FullTypeName, string Site) site = Site(reader, method);
                if (!calls.TryGetValue(site, out List<Callee>? list))
                {
                    calls[site] = list = [];
                }

                list.AddRange(callees);
            }
        }

        return ([.. calls.Select(pair => new MethodCalls(pair.Key.FullTypeName, Site: pair.Key.Site, Callees: pair.Value))], wrappers);
    }

    private static List<Callee> Callees(MetadataReader reader, MethodBodyBlock body)
    {
        List<Callee> callees = [];
        BlobReader il = body.GetILReader();
        while (il.RemainingBytes > 0)
        {
            short value = il.ReadByte();
            if (value == 0xFE)
            {
                value = unchecked((short)(0xFE_00 | il.ReadByte()));
            }

            OperandType operandType = s_operandTypes[value];
            if (operandType == OperandType.InlineMethod)
            {
                int token = il.ReadInt32();
                bool isVirtual = value == OpCodes.Callvirt.Value || value == OpCodes.Ldvirtftn.Value;
                if (Resolve(reader, handle: MetadataTokens.EntityHandle(token), isVirtual) is Callee callee)
                {
                    callees.Add(callee);
                }

                continue;
            }

            // The size is read first: a switch reads its count of targets and moves the offset.
            int operandSize = OperandSize(operandType, ref il);
            il.Offset += operandSize;
        }

        return callees;
    }

    // The bytes of an operand that is not a method token. A switch carries its count of targets.
    private static int OperandSize(OperandType operandType, ref BlobReader il) => operandType == OperandType.InlineNone ? 0
        : operandType is OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar ? 1
        : operandType == OperandType.InlineVar ? 2
        : operandType is OperandType.InlineI8 or OperandType.InlineR ? 8
        : operandType == OperandType.InlineSwitch ? 4 * il.ReadInt32()
        : 4;

    private static Callee? Resolve(MetadataReader reader, EntityHandle handle, bool isVirtual)
    {
        if (handle.Kind == HandleKind.MethodDefinition)
        {
            MethodDefinition definition = reader.GetMethodDefinition((MethodDefinitionHandle)handle);
            (string definitionNamespace, string definitionType, string definitionFullType) = TypeName(reader, handle: definition.GetDeclaringType());
            return new Callee(definitionNamespace, TypeName: definitionType, FullTypeName: definitionFullType, Name: reader.GetString(definition.Name), isVirtual);
        }

        if (handle.Kind == HandleKind.MemberReference)
        {
            MemberReference reference = reader.GetMemberReference((MemberReferenceHandle)handle);
            (string referenceNamespace, string referenceType, string referenceFullType) = TypeName(reader, handle: reference.Parent);
            return new Callee(referenceNamespace, TypeName: referenceType, FullTypeName: referenceFullType, Name: reader.GetString(reference.Name), isVirtual);
        }

        return handle.Kind == HandleKind.MethodSpecification
            ? Resolve(reader, handle: reader.GetMethodSpecification((MethodSpecificationHandle)handle).Method, isVirtual)
            : null;
    }

    // The full name is the one of reflection: a nested type follows its outer type and a plus sign.
    private static (string Namespace, string Name, string FullName) TypeName(MetadataReader reader, EntityHandle handle)
    {
        if (handle.Kind == HandleKind.TypeDefinition)
        {
            TypeDefinition definition = reader.GetTypeDefinition((TypeDefinitionHandle)handle);
            TypeDefinitionHandle outer = definition.GetDeclaringType();
            return NamedType(reader, typeNamespace: definition.Namespace, name: definition.Name, outer: outer.IsNil ? null : outer);
        }

        if (handle.Kind == HandleKind.TypeReference)
        {
            TypeReference reference = reader.GetTypeReference((TypeReferenceHandle)handle);
            return NamedType(reader, typeNamespace: reference.Namespace, name: reference.Name,
                outer: reference.ResolutionScope.Kind == HandleKind.TypeReference ? reference.ResolutionScope : null);
        }

        if (handle.Kind == HandleKind.TypeSpecification)
        {
            // A generic instance: GENERICINST, CLASS or VALUETYPE, then the generic type.
            BlobReader blob = reader.GetBlobReader(reader.GetTypeSpecification((TypeSpecificationHandle)handle).Signature);
            if (blob.ReadSignatureTypeCode() == SignatureTypeCode.GenericTypeInstance)
            {
                return TypeName(reader, handle: ReadGenericType(ref blob));
            }
        }

        return ("", "", "");
    }

    private static (string Namespace, string Name, string FullName) NamedType(MetadataReader reader, StringHandle typeNamespace, StringHandle name, EntityHandle? outer)
    {
        string typeName = reader.GetString(name);
        if (outer is EntityHandle outerHandle)
        {
            (string outerNamespace, _, string outerFullName) = TypeName(reader, handle: outerHandle);
            return (outerNamespace, typeName, $"{outerFullName}+{typeName}");
        }

        string namespaceName = reader.GetString(typeNamespace);
        return (namespaceName, typeName, namespaceName.Length == 0 ? typeName : $"{namespaceName}.{typeName}");
    }

    private static EntityHandle ReadGenericType(ref BlobReader blob)
    {
        _ = blob.ReadSignatureTypeCode();
        return blob.ReadTypeHandle();
    }

    // The method as written in source: a compiler-generated method or type takes the name of the
    // source method that holds it (<Outer>b__0_0, <Outer>g__Local|0_0, <Outer>d__3.MoveNext).
    private static (string FullTypeName, string Site) Site(MetadataReader reader, MethodDefinition method)
    {
        string methodName = reader.GetString(method.Name);
        TypeDefinitionHandle typeHandle = method.GetDeclaringType();
        string? generatedFrom = SourceName(methodName);
        while (true)
        {
            TypeDefinition type = reader.GetTypeDefinition(typeHandle);
            string typeName = reader.GetString(type.Name);
            if (!typeName.StartsWith('<') || type.GetDeclaringType().IsNil)
            {
                return (TypeName(reader, handle: typeHandle).FullName, $"{typeName}.{generatedFrom ?? methodName}");
            }

            generatedFrom ??= SourceName(typeName);
            typeHandle = type.GetDeclaringType();
        }
    }

    private static string? SourceName(string generatedName)
    {
        if (!generatedName.StartsWith('<'))
        {
            return null;
        }

        int end = generatedName.IndexOf('>', comparisonType: StringComparison.Ordinal);
        return end > 1 ? generatedName[1..end] : null;
    }
}
