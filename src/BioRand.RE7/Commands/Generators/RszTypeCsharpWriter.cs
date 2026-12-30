using IntelOrca.Biohazard.REE.Rsz;
using System.Collections.Immutable;

namespace BioRand.RE7.Commands;

internal sealed class RszTypeCsharpWriter {
    private const string Modifier = "public";

    public bool GenerateEnums { get; set; }
    public bool UseEnumTypes { get; set; } = true;
    public string? EnumNamespace { get; set; } = nameof(Enums);

    private sealed class CsharpWriter {
        private readonly StringBuilder _sb = new();
        private int _indent;

        public void AppendLine(string line) {
            _sb.Append(new string(' ', _indent * 4));
            _sb.Append(line);
            _sb.AppendLine();
        }

        public void BeginNamespaceBlock(string ns) {
            AppendLine($"namespace {ns} {{");
            Indent();
        }

        public void BeginEnumBlock(string name) {
            AppendLine($"{Modifier} enum {name} {{");
            Indent();
        }

        public void BeginClassBlock(string name, string? parentName) {
            var suffix = parentName == null ? "" : $" : {parentName}";
            AppendLine($"{Modifier} class {name}{suffix} {{");
            Indent();
        }

        public void Property(string type, string name, string? initializer) {
            if (initializer == null) {
                AppendLine($"public {type} {name} {{ get; set; }}");
            } else {
                AppendLine($"public {type} {name} {{ get; set; }} = {initializer};");
            }
        }

        public void EndBlock() {
            Outdent();
            AppendLine("}");
        }

        public void Indent() => _indent++;

        public void Outdent() => _indent--;

        public override string ToString() => _sb.ToString();
    }

    public string Generate(RszType rszType) => Generate([rszType]);

    public string Generate(IEnumerable<RszType> rszTypes) {
        var writer = new CsharpWriter();
        var allTypes = new List<RszType>();
        foreach (var rszType in rszTypes) {
            FindTypes(allTypes, rszType);
        }

        foreach (var group in allTypes.GroupBy(x => x.Namespace)) {
            writer.BeginNamespaceBlock(group.Key);
            foreach (var item in group) {
                if (item.IsEnum) {
                    if (GenerateEnums) {
                        writer.BeginEnumBlock(item.NameWithoutNamespace);
                        writer.EndBlock();
                    }
                } else {
                    WriteType(item);
                }
            }

            writer.EndBlock();
        }

        return writer.ToString();

        void WriteType(RszType t) {
            if (t.Name.Contains("[]", StringComparison.Ordinal) || t.Name.Contains('<', StringComparison.Ordinal))
                return;

            string? parentName = null;
            RszType? parentType = null;
            if (t.Parent != null && allTypes.Contains(t.Parent)) {
                parentType = t.Parent;
                parentName = t.Parent.Namespace == t.Namespace ? t.Parent.NameWithoutNamespace : t.Parent.Name;
            }

            writer.BeginClassBlock(t.NameWithoutNamespace, parentName);
            foreach (var field in t.Fields) {
                if (parentType != null && t.IsFieldInherited(field.Name))
                    continue;

                var fieldTypeName = GetFieldTypeName(field);
                if (field.IsArray) {
                    writer.Property($"System.Collections.Generic.List<{fieldTypeName}>", field.Name, "[]");
                } else {
                    writer.Property(fieldTypeName, field.Name, GetInitializer(field));
                }
            }

            foreach (var nested in t.Repository.GetNestedTypes(t)) {
                WriteType(nested);
            }

            writer.EndBlock();
        }
    }

    private static string? GetInitializer(RszTypeField f) {
        if (f.Type == RszFieldType.String)
            return "\"\"";
        if (f.ObjectType != null)
            return null;
        return "new()";
    }

    private string GetFieldTypeName(RszTypeField field) {
        var objectType = field.ObjectType;
        if (objectType != null && objectType.IsEnum) {
            if (UseEnumTypes) {
                return string.IsNullOrWhiteSpace(EnumNamespace)
                    ? objectType.Name
                    : $"{EnumNamespace}.{objectType.Name}";
            }

            if (!GenerateEnums) {
                objectType = objectType.Fields[0].ObjectType;
            }
        }

        return field.Type switch {
            RszFieldType.Bool => "bool",
            RszFieldType.S8 => "sbyte",
            RszFieldType.U8 => "byte",
            RszFieldType.S16 => "short",
            RszFieldType.U16 => "ushort",
            RszFieldType.S32 => "int",
            RszFieldType.U32 => "uint",
            RszFieldType.S64 => "long",
            RszFieldType.U64 => "ulong",
            RszFieldType.F32 => "float",
            RszFieldType.F64 => "double",
            RszFieldType.Vec2 => "System.Numerics.Vector2",
            RszFieldType.Vec3 => "System.Numerics.Vector3",
            RszFieldType.Vec4 => "System.Numerics.Vector4",
            RszFieldType.Quaternion => "System.Numerics.Quaternion",
            RszFieldType.Guid or RszFieldType.GameObjectRef => "System.Guid",
            RszFieldType.Range => "IntelOrca.Biohazard.REE.Rsz.Native.Range",
            RszFieldType.KeyFrame => "IntelOrca.Biohazard.REE.Rsz.Native.KeyFrame",
            RszFieldType.String => "string",
            RszFieldType.UserData => "RszUserDataNode",
            RszFieldType.Resource => "RszResourceNode",
            _ => objectType?.Name ?? "object",
        };
    }

    private void FindTypes(List<RszType> types, RszType type) {
        if (type.Name.StartsWith("System.", StringComparison.Ordinal) ||
            type.Name.StartsWith("via.", StringComparison.Ordinal)) {
            return;
        }

        if (type.IsEnum && !GenerateEnums)
            return;

        if (types.Contains(type))
            return;

        if (type.Repository.FromName(type.Namespace) == null) {
            types.Add(type);
        }

        foreach (var child in type.Children.OrderBy(x => x.Name, StringComparer.Ordinal)) {
            if (!types.Contains(child)) {
                types.Add(child);
            }
        }

        foreach (var field in type.Fields) {
            if (field.ObjectType != null) {
                FindTypes(types, field.ObjectType);
            }
        }
    }
}
