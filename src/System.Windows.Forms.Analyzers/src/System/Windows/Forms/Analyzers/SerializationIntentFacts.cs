// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.CodeAnalysis;

namespace System.Windows.Forms.Analyzers;

/// <summary>
///  Recognizes property serialization metadata and reflection-based conventions in both languages.
/// </summary>
internal static class SerializationIntentFacts
{
    private static readonly byte[] s_componentModelToken = [0xb0, 0x3f, 0x5f, 0x7f, 0x11, 0xd5, 0x0a, 0x3a];
    private static readonly byte[] s_frameworkToken = [0xb7, 0x7a, 0x5c, 0x56, 0x19, 0x34, 0xe0, 0x89];
    private static readonly byte[] s_netStandardToken = [0xcc, 0x7b, 0x13, 0xff, 0xcd, 0x2d, 0xdd, 0x51];
    private static readonly byte[] s_coreLibToken = [0x7c, 0xec, 0x85, 0xd7, 0xbe, 0xa7, 0x79, 0x8e];

    public static bool HasSerializationAttribute(IPropertySymbol property, Compilation compilation)
    {
        INamedTypeSymbol? defaultValue = GetReferencedType("System.ComponentModel.DefaultValueAttribute");
        INamedTypeSymbol? visibility = GetReferencedType("System.ComponentModel.DesignerSerializationVisibilityAttribute");

        foreach (AttributeData attribute in property.GetAttributes())
        {
            for (INamedTypeSymbol? type = attribute.AttributeClass; type is not null; type = type.BaseType)
            {
                if (SymbolEqualityComparer.Default.Equals(type, defaultValue)
                    || SymbolEqualityComparer.Default.Equals(type, visibility))
                {
                    return true;
                }
            }
        }

        return false;

        INamedTypeSymbol? GetReferencedType(string metadataName)
            => compilation.GetTypesByMetadataName(metadataName).FirstOrDefault(
                type => !SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, compilation.Assembly)
                    && IsFrameworkAssembly(type.ContainingAssembly));
    }

    public static bool HasShouldSerializeMethod(IPropertySymbol property)
    {
        string name = $"ShouldSerialize{property.MetadataName}";
        for (INamedTypeSymbol? type = property.ContainingType; type is not null; type = type.BaseType)
        {
            bool inherited = !SymbolEqualityComparer.Default.Equals(type, property.ContainingType);
            IMethodSymbol[] candidates = type.GetMembers(name)
                .OfType<IMethodSymbol>()
                .Where(m => m.MetadataName == name
                    && m.MethodKind is MethodKind.Ordinary or MethodKind.DeclareMethod
                    && m.Parameters.IsEmpty
                    && (!inherited || (m.DeclaredAccessibility != Accessibility.Private && !m.IsStatic)))
                .ToArray();

            if (candidates.Length > 0)
            {
                // Reflection selects the nearest zero-argument signature, not an arbitrary overload.
                return candidates.Length == 1
                    && !candidates[0].IsGenericMethod
                    && !candidates[0].IsVararg
                    && !candidates[0].ReturnsByRef
                    && !candidates[0].ReturnsByRefReadonly
                    && candidates[0].ReturnType.SpecialType == SpecialType.System_Boolean;
            }
        }

        return false;
    }

    private static bool IsFrameworkAssembly(IAssemblySymbol assembly)
    {
        byte[]? token = assembly.Identity.Name switch
        {
            "System.Runtime" or "System.ComponentModel.Primitives" => s_componentModelToken,
            "System" or "mscorlib" => s_frameworkToken,
            "netstandard" => s_netStandardToken,
            "System.Private.CoreLib" => s_coreLibToken,
            _ => null
        };

        return token is not null && assembly.Identity.PublicKeyToken.SequenceEqual(token);
    }
}
