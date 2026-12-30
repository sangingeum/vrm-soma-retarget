using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// Produces a deterministic, human-readable, diffable text representation of an assembly's
/// publicly visible API surface (types, enums and their values, fields/constants, constructors,
/// properties, events, and methods including nullability and default parameter values).
/// </summary>
internal static class PublicApiFormatter
{
    public static string FormatAssembly(Assembly assembly)
    {
        var nullability = new NullabilityInfoContext();
        var sb = new StringBuilder();
        var types = assembly.GetTypes()
            .Where(IsPubliclyVisible)
            .OrderBy(t => t.Namespace ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(t => t.FullName ?? t.Name, StringComparer.Ordinal)
            .ToList();

        for (var i = 0; i < types.Count; i++)
        {
            if (i > 0)
            {
                sb.Append('\n');
            }

            FormatType(sb, types[i], nullability);
        }

        return sb.ToString();
    }

    public static string NormalizeLineEndings(string text)
        => text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\r", "\n", StringComparison.Ordinal);

    /// <summary>
    /// Compares the expected snapshot against the actual reflected API and returns a compact
    /// line-level diff showing removed (<c>-</c>) and added (<c>+</c>) declarations, or an empty
    /// string when the two surfaces are identical.
    /// </summary>
    public static string DescribeDiff(string expectedSnapshot, string actualSnapshot)
    {
        var expected = NormalizeLineEndings(expectedSnapshot);
        var actual = NormalizeLineEndings(actualSnapshot);
        if (string.Equals(expected, actual, StringComparison.Ordinal))
        {
            return string.Empty;
        }

        var expectedLines = expected.Split('\n');
        var actualLines = actual.Split('\n');

        // Build per-type sections so diffs identify which type changed even when member lines repeat.
        var expectedEntries = AnnotateWithTypeContext(expectedLines);
        var actualEntries = AnnotateWithTypeContext(actualLines);

        var expectedSet = new HashSet<string>(expectedEntries, StringComparer.Ordinal);
        var actualSet = new HashSet<string>(actualEntries, StringComparer.Ordinal);

        var removed = expectedEntries.Where(line => !actualSet.Contains(line)).ToList();
        var added = actualEntries.Where(line => !expectedSet.Contains(line)).ToList();

        var sb = new StringBuilder();
        if (removed.Count > 0)
        {
            sb.AppendLine("Removed or modified declarations (present in snapshot, absent in assembly):");
            foreach (var line in removed)
            {
                sb.Append("  - ").AppendLine(line);
            }
        }

        if (added.Count > 0)
        {
            sb.AppendLine("Added or modified declarations (present in assembly, absent in snapshot):");
            foreach (var line in added)
            {
                sb.Append("  + ").AppendLine(line);
            }
        }

        if (removed.Count == 0 && added.Count == 0)
        {
            // Order or whitespace-only difference: find the first differing line.
            var min = Math.Min(expectedLines.Length, actualLines.Length);
            for (var i = 0; i < min; i++)
            {
                if (!string.Equals(expectedLines[i], actualLines[i], StringComparison.Ordinal))
                {
                    sb.AppendLine($"Ordering/formatting mismatch at line {i + 1}:");
                    sb.Append("  - ").AppendLine(expectedLines[i]);
                    sb.Append("  + ").AppendLine(actualLines[i]);
                    break;
                }
            }

            if (sb.Length == 0)
            {
                sb.AppendLine($"Line count mismatch: snapshot has {expectedLines.Length} lines, assembly has {actualLines.Length} lines.");
            }
        }

        return sb.ToString().TrimEnd();
    }

    private static List<string> AnnotateWithTypeContext(string[] lines)
    {
        var result = new List<string>(lines.Length);
        var currentType = string.Empty;
        foreach (var line in lines)
        {
            if (string.IsNullOrEmpty(line))
            {
                continue;
            }

            if (!line.StartsWith("  ", StringComparison.Ordinal))
            {
                currentType = line;
                result.Add(line);
            }
            else
            {
                result.Add($"{currentType} :: {line.TrimStart()}");
            }
        }

        return result;
    }

    private static bool IsPubliclyVisible(Type t)
    {
        if (t.IsPublic)
        {
            return true;
        }

        if (t.IsNestedPublic && t.DeclaringType is not null)
        {
            return IsPubliclyVisible(t.DeclaringType);
        }

        return false;
    }

    private static void FormatType(StringBuilder sb, Type type, NullabilityInfoContext nullability)
    {
        sb.Append(FormatTypeHeader(type)).Append('\n');

        if (type.IsEnum)
        {
            var underlying = Enum.GetUnderlyingType(type);
            var names = Enum.GetNames(type);
            var items = names.Select(n =>
            {
                var raw = Convert.ChangeType(Enum.Parse(type, n), underlying, CultureInfo.InvariantCulture);
                var numeric = Convert.ToInt64(raw, CultureInfo.InvariantCulture);
                return (Name: n, Numeric: numeric, Text: Convert.ToString(raw, CultureInfo.InvariantCulture)!);
            })
            .OrderBy(x => x.Numeric)
            .ThenBy(x => x.Name, StringComparer.Ordinal);

            foreach (var item in items)
            {
                sb.Append("  ").Append(item.Name).Append(" = ").Append(item.Text).Append('\n');
            }

            return;
        }

        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        var fields = type.GetFields(flags)
            .Where(f => !f.IsSpecialName && IsVisibleMember(f.IsPublic, f.IsFamily, f.IsFamilyOrAssembly, type))
            .OrderBy(f => f.IsLiteral ? 0 : f.IsStatic ? 1 : 2)
            .ThenBy(f => f.Name, StringComparer.Ordinal);

        foreach (var f in fields)
        {
            sb.Append("  ").Append(FormatField(f, nullability)).Append('\n');
        }

        var ctors = type.GetConstructors(flags)
            .Where(c => !c.IsStatic && IsVisibleMember(c.IsPublic, c.IsFamily, c.IsFamilyOrAssembly, type))
            .Select(c => FormatConstructor(type, c, nullability))
            .OrderBy(s => s, StringComparer.Ordinal);

        foreach (var c in ctors)
        {
            sb.Append("  ").Append(c).Append('\n');
        }

        var props = type.GetProperties(flags)
            .Where(p => IsVisibleProperty(p, type))
            .Select(p => FormatProperty(p, type, nullability))
            .OrderBy(s => s, StringComparer.Ordinal);

        foreach (var p in props)
        {
            sb.Append("  ").Append(p).Append('\n');
        }

        var events = type.GetEvents(flags)
            .Where(e => e.AddMethod is not null && IsVisibleMember(e.AddMethod.IsPublic, e.AddMethod.IsFamily, e.AddMethod.IsFamilyOrAssembly, type))
            .Select(e => FormatEvent(e, nullability))
            .OrderBy(s => s, StringComparer.Ordinal);

        foreach (var e in events)
        {
            sb.Append("  ").Append(e).Append('\n');
        }

        var methods = type.GetMethods(flags)
            .Where(m => IsVisibleMethod(m, type))
            .Select(m => FormatMethod(m, nullability))
            .OrderBy(s => s, StringComparer.Ordinal);

        foreach (var m in methods)
        {
            sb.Append("  ").Append(m).Append('\n');
        }
    }

    private static bool IsVisibleMember(bool isPublic, bool isFamily, bool isFamilyOrAssembly, Type declaringType)
    {
        if (isPublic)
        {
            return true;
        }

        return !declaringType.IsSealed && (isFamily || isFamilyOrAssembly);
    }

    private static bool IsVisibleProperty(PropertyInfo p, Type declaringType)
    {
        var getter = p.GetGetMethod(true);
        var setter = p.GetSetMethod(true);
        var visGet = getter is not null && IsVisibleMember(getter.IsPublic, getter.IsFamily, getter.IsFamilyOrAssembly, declaringType);
        var visSet = setter is not null && IsVisibleMember(setter.IsPublic, setter.IsFamily, setter.IsFamilyOrAssembly, declaringType);
        return visGet || visSet;
    }

    private static bool IsVisibleMethod(MethodInfo m, Type declaringType)
    {
        if (m.IsSpecialName && !m.Name.StartsWith("op_", StringComparison.Ordinal))
        {
            return false;
        }

        if (m.Name == "<Clone>$")
        {
            return false;
        }

        return IsVisibleMember(m.IsPublic, m.IsFamily, m.IsFamilyOrAssembly, declaringType);
    }

    private static string FormatTypeHeader(Type type)
    {
        var sb = new StringBuilder();
        sb.Append("public ");
        if (type.IsEnum)
        {
            sb.Append("enum ").Append(FormatFullTypeName(type));
            var underlying = Enum.GetUnderlyingType(type);
            if (underlying != typeof(int))
            {
                sb.Append(" : ").Append(FormatTypeName(underlying));
            }

            return sb.ToString();
        }

        if (type.IsInterface)
        {
            sb.Append("interface ");
        }
        else if (type.IsValueType)
        {
            if (type.GetCustomAttributes(typeof(IsReadOnlyAttribute), false).Length > 0)
            {
                sb.Append("readonly ");
            }

            sb.Append("struct ");
        }
        else if (type.IsAbstract && type.IsSealed)
        {
            sb.Append("static class ");
        }
        else if (type.IsAbstract)
        {
            sb.Append("abstract class ");
        }
        else if (type.IsSealed)
        {
            sb.Append("sealed class ");
        }
        else
        {
            sb.Append("class ");
        }

        sb.Append(FormatFullTypeName(type));

        var bases = new List<string>();
        if (!type.IsInterface && !type.IsValueType && type.BaseType is not null && type.BaseType != typeof(object))
        {
            bases.Add(FormatTypeName(type.BaseType));
        }

        var interfaces = type.GetInterfaces()
            .Where(IsPubliclyVisible)
            .Select(FormatTypeName)
            .OrderBy(s => s, StringComparer.Ordinal);
        bases.AddRange(interfaces);

        if (bases.Count > 0)
        {
            sb.Append(" : ").Append(string.Join(", ", bases));
        }

        return sb.ToString();
    }

    private static string FormatField(FieldInfo f, NullabilityInfoContext nullability)
    {
        var sb = new StringBuilder();
        sb.Append(f.IsPublic ? "public " : "protected ");
        if (f.IsLiteral)
        {
            sb.Append("const ");
        }
        else
        {
            if (f.IsStatic)
            {
                sb.Append("static ");
            }

            if (f.IsInitOnly)
            {
                sb.Append("readonly ");
            }
        }

        sb.Append(FormatTypeWithNullability(f.FieldType, nullability.Create(f)));
        sb.Append(' ').Append(f.Name);
        if (f.IsLiteral)
        {
            sb.Append(" = ").Append(FormatLiteral(f.GetRawConstantValue(), f.FieldType));
        }

        return sb.ToString();
    }

    private static string FormatConstructor(Type type, ConstructorInfo c, NullabilityInfoContext nullability)
    {
        var acc = c.IsPublic ? "public " : "protected ";
        var name = StripGenericArity(type.Name);
        return $"{acc}{name}({FormatParameters(c.GetParameters(), nullability)})";
    }

    private static string FormatProperty(PropertyInfo p, Type declaringType, NullabilityInfoContext nullability)
    {
        var getter = p.GetGetMethod(true);
        var setter = p.GetSetMethod(true);
        var visGet = getter is not null && IsVisibleMember(getter.IsPublic, getter.IsFamily, getter.IsFamilyOrAssembly, declaringType);
        var visSet = setter is not null && IsVisibleMember(setter.IsPublic, setter.IsFamily, setter.IsFamilyOrAssembly, declaringType);

        var primary = visGet ? getter! : setter!;
        var sb = new StringBuilder();
        sb.Append(primary.IsPublic ? "public " : "protected ");
        if (primary.IsStatic)
        {
            sb.Append("static ");
        }

        sb.Append(FormatTypeWithNullability(p.PropertyType, nullability.Create(p)));
        sb.Append(' ').Append(p.Name);

        var idx = p.GetIndexParameters();
        if (idx.Length > 0)
        {
            sb.Append('[').Append(FormatParameters(idx, nullability)).Append(']');
        }

        sb.Append(" { ");
        if (visGet)
        {
            if (!getter!.IsPublic && primary.IsPublic)
            {
                sb.Append("protected ");
            }

            sb.Append("get; ");
        }

        if (visSet)
        {
            if (!setter!.IsPublic && primary.IsPublic)
            {
                sb.Append("protected ");
            }

            var isInit = setter.ReturnParameter.GetRequiredCustomModifiers().Any(m => m.Name == "IsExternalInit");
            sb.Append(isInit ? "init; " : "set; ");
        }

        sb.Append('}');
        return sb.ToString();
    }

    private static string FormatEvent(EventInfo e, NullabilityInfoContext nullability)
    {
        var add = e.AddMethod!;
        var acc = add.IsPublic ? "public " : "protected ";
        var st = add.IsStatic ? "static " : string.Empty;
        return $"{acc}{st}event {FormatTypeWithNullability(e.EventHandlerType!, nullability.Create(e))} {e.Name}";
    }

    private static string FormatMethod(MethodInfo m, NullabilityInfoContext nullability)
    {
        var sb = new StringBuilder();
        sb.Append(m.IsPublic ? "public " : "protected ");
        if (m.IsStatic)
        {
            sb.Append("static ");
        }
        else if (m.IsAbstract)
        {
            sb.Append("abstract ");
        }
        else if (m.IsVirtual && (m.Attributes & MethodAttributes.NewSlot) == 0 && m.GetBaseDefinition() != m)
        {
            sb.Append("override ");
        }
        else if (m.IsVirtual && !m.IsFinal)
        {
            sb.Append("virtual ");
        }

        sb.Append(FormatTypeWithNullability(m.ReturnType, nullability.Create(m.ReturnParameter)));
        sb.Append(' ').Append(m.Name);
        if (m.IsGenericMethodDefinition)
        {
            sb.Append('<').Append(string.Join(", ", m.GetGenericArguments().Select(a => a.Name))).Append('>');
        }

        sb.Append('(').Append(FormatParameters(m.GetParameters(), nullability)).Append(')');
        return sb.ToString();
    }

    private static string FormatParameters(ParameterInfo[] parameters, NullabilityInfoContext nullability)
    {
        return string.Join(", ", parameters.Select(p =>
        {
            var sb = new StringBuilder();
            if (p.GetCustomAttribute<ParamArrayAttribute>() is not null)
            {
                sb.Append("params ");
            }

            var pt = p.ParameterType;
            if (pt.IsByRef)
            {
                if (p.IsOut)
                {
                    sb.Append("out ");
                }
                else if (p.IsIn)
                {
                    sb.Append("in ");
                }
                else
                {
                    sb.Append("ref ");
                }

                pt = pt.GetElementType()!;
            }

            sb.Append(FormatTypeWithNullability(pt, nullability.Create(p)));
            sb.Append(' ').Append(p.Name);

            if (p.HasDefaultValue)
            {
                sb.Append(" = ").Append(FormatLiteral(p.DefaultValue, pt));
            }

            return sb.ToString();
        }));
    }

    private static string FormatLiteral(object? value, Type? targetType = null)
    {
        if (value is null)
        {
            if (targetType is not null && targetType.IsValueType && Nullable.GetUnderlyingType(targetType) is null)
            {
                return "default";
            }

            return "null";
        }

        if (targetType is not null && targetType.IsEnum)
        {
            var enumName = Enum.GetName(targetType, value);
            if (enumName is not null)
            {
                return $"{targetType.Name}.{enumName}";
            }
        }

        return value switch
        {
            string s => "\"" + s.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"",
            char c => "'" + c + "'",
            bool b => b ? "true" : "false",
            float f => f.ToString("R", CultureInfo.InvariantCulture) + "f",
            double d => d.ToString("R", CultureInfo.InvariantCulture) + "d",
            decimal m => m.ToString(CultureInfo.InvariantCulture) + "m",
            long l => l.ToString(CultureInfo.InvariantCulture) + "L",
            ulong ul => ul.ToString(CultureInfo.InvariantCulture) + "UL",
            uint ui => ui.ToString(CultureInfo.InvariantCulture) + "U",
            _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "null"
        };
    }

    private static string FormatFullTypeName(Type type)
    {
        if (type.IsNested && type.DeclaringType is not null)
        {
            return FormatFullTypeName(type.DeclaringType) + "." + StripGenericArity(type.Name) + FormatGenericArgs(type);
        }

        var ns = string.IsNullOrEmpty(type.Namespace) ? string.Empty : type.Namespace + ".";
        return ns + StripGenericArity(type.Name) + FormatGenericArgs(type);
    }

    private static string FormatGenericArgs(Type type)
    {
        if (!type.IsGenericType)
        {
            return string.Empty;
        }

        var args = type.GetGenericArguments();
        return "<" + string.Join(", ", args.Select(FormatTypeName)) + ">";
    }

    private static string FormatTypeWithNullability(Type type, NullabilityInfo info)
    {
        if (type.IsByRef)
        {
            type = type.GetElementType()!;
        }

        if (type.IsArray)
        {
            var elem = FormatTypeWithNullability(type.GetElementType()!, info.ElementType ?? info);
            var suffix = info.ReadState == NullabilityState.Nullable ? "?" : string.Empty;
            return elem + "[" + new string(',', type.GetArrayRank() - 1) + "]" + suffix;
        }

        if (Nullable.GetUnderlyingType(type) is Type underlying)
        {
            return FormatTypeName(underlying) + "?";
        }

        if (type.IsGenericType)
        {
            var defName = StripGenericArity(type.Name);
            var args = type.GetGenericArguments();
            var argInfos = info.GenericTypeArguments;
            var formattedArgs = new string[args.Length];
            for (var i = 0; i < args.Length; i++)
            {
                formattedArgs[i] = i < argInfos.Length
                    ? FormatTypeWithNullability(args[i], argInfos[i])
                    : FormatTypeName(args[i]);
            }

            var suffix = !type.IsValueType && info.ReadState == NullabilityState.Nullable ? "?" : string.Empty;
            return $"{defName}<{string.Join(", ", formattedArgs)}>{suffix}";
        }

        var baseName = FormatTypeName(type);
        if (!type.IsValueType && info.ReadState == NullabilityState.Nullable)
        {
            return baseName + "?";
        }

        return baseName;
    }

    private static string FormatTypeName(Type type)
    {
        if (type.IsGenericParameter)
        {
            return type.Name;
        }

        if (type.IsArray)
        {
            return FormatTypeName(type.GetElementType()!) + "[" + new string(',', type.GetArrayRank() - 1) + "]";
        }

        if (Nullable.GetUnderlyingType(type) is Type underlying)
        {
            return FormatTypeName(underlying) + "?";
        }

        if (type == typeof(void)) return "void";
        if (type == typeof(bool)) return "bool";
        if (type == typeof(byte)) return "byte";
        if (type == typeof(sbyte)) return "sbyte";
        if (type == typeof(short)) return "short";
        if (type == typeof(ushort)) return "ushort";
        if (type == typeof(int)) return "int";
        if (type == typeof(uint)) return "uint";
        if (type == typeof(long)) return "long";
        if (type == typeof(ulong)) return "ulong";
        if (type == typeof(float)) return "float";
        if (type == typeof(double)) return "double";
        if (type == typeof(decimal)) return "decimal";
        if (type == typeof(string)) return "string";
        if (type == typeof(char)) return "char";
        if (type == typeof(object)) return "object";

        if (type.IsGenericType)
        {
            var defName = StripGenericArity(type.Name);
            var args = type.GetGenericArguments().Select(FormatTypeName);
            return $"{defName}<{string.Join(", ", args)}>";
        }

        return type.Name;
    }

    private static string StripGenericArity(string name)
    {
        var tick = name.IndexOf('`');
        return tick >= 0 ? name[..tick] : name;
    }
}
