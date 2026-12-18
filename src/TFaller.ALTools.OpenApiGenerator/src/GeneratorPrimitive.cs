using Microsoft.OpenApi;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using TFaller.ALTools.Transformation;

namespace TFaller.ALTools.OpenApiGenerator;

public class GeneratorPrimitive(Generator generator) : IGenerator
{
    public static readonly HashSet<JsonSchemaType?> SupportedTypes = [
        JsonSchemaType.Boolean,
        JsonSchemaType.Integer,
        JsonSchemaType.String,
        JsonSchemaType.Number,
    ];

    private readonly Generator _generator = generator;

    public GenerationStatus GenerateCode(StringBuilder code, string name, IOpenApiSchema schema, bool required)
    {
        if (!SupportedTypes.Contains(schema.Type))
            return GenerationStatus.Nothing;

        var status = GenerationStatus.Getter | GenerationStatus.Setter;

        CreateGetterCode(code, name, schema);
        CreateSetterCode(code, name, schema);

        if (_generator.GenerateValidate)
        {
            CreateValidateCode(code, name, schema, required);
            status |= GenerationStatus.Validate;
        }

        return status;
    }

    private void CreateGetterCode(StringBuilder code, string name, IOpenApiSchema schema)
    {
        var alName = _generator.ALName(name);
        var type = GetALTypeDefintionBySchema(schema);

        code.Append($@"
            procedure {alName}(): {type}
            var Token: JsonToken;
            begin
                J.Get('{name}', Token);
                exit(Token.AsValue().As{type}());
            end;
        ");

        if (schema.Enum?.Count > 0)
        {
            foreach (var value in schema.Enum)
            {
                var v = EnumLiteral(value);
                var k = _generator.ALName(v.Trim('\''));

                code.AppendLine($@"
                    procedure {Formatter.CombineIdentifiers("Enum", alName, k)}(): {type}
                    begin
                        exit({v});
                    end;");
            }
        }
    }

    private void CreateSetterCode(StringBuilder code, string name, IOpenApiSchema schema)
    {
        var alName = _generator.ALName(name);
        var type = GetALTypeDefintionBySchema(schema);

        code.Append($@"
            procedure {alName}({alName}: {type})
            begin
                if J.Contains('{name}') then
                    J.Replace('{name}', {alName})
                else
                    J.Add('{name}', {alName});
            end;
        ");
    }

    public void CreateValidateCode(StringBuilder code, string name, IOpenApiSchema schema, bool required)
    {
        var alName = _generator.ALName(name);
        var type = GetALTypeDefintionBySchema(schema);

        code.AppendLine($@"
            {_generator.ValidatePropModifier}procedure {Formatter.CombineIdentifiers("Validate", alName)}(Path: Text): Text
            var Token: JsonToken;
            begin
        ");

        // basic value check 

        code.AppendLine($@"if not J.Contains('{name}') then");

        if (required)
        {
            code.AppendLine($@"exit(Path + '.{name} is required');");
        }
        else
        {
            code.AppendLine($@"exit('');");
        }

        code.AppendLine($@"J.Get('{name}', Token);");

        if (!required)
        {
            // because we treat null as missing value, we skip all other checks if value is null
            code.Append($@"if Token.AsValue().IsNull() then exit('');");
        }

        if (schema.Enum?.Count > 0)
        {
            code.Append($@"if not (Token.AsValue().As{type}() in [");

            foreach (var value in schema.Enum)
            {
                code.Append(EnumLiteral(value));
                code.Append(',');
            }
            code.Length--;

            code.AppendLine($@"]) then 
                    exit(Path + '.{name} value is not in enum');
                ");
        }

        if (schema.Type == JsonSchemaType.String)
        {
            if (schema.MaxLength.HasValue)
            {
                code.AppendLine($@"
                    if StrLen(Token.AsValue().As{type}()) > {schema.MaxLength.Value} then
                        exit(Path + '.{name} length is greater than {schema.MaxLength.Value}');
                ");
            }

            if (schema.MinLength.HasValue)
            {
                code.AppendLine($@"
                    if StrLen(Token.AsValue().As{type}()) < {schema.MinLength.Value} then
                        exit(Path + '.{name} length is less than {schema.MinLength.Value}');
                ");
            }
        }

        if (!_generator.GenerateValidatePerProp)
        {
            // Supress unused variable warning for Path.
            // For some validation code it might not be used.
            // We use this, because it is less code than pragma and because pragma is not supported in older AL versions.
            code.AppendLine("Path := Path;");
        }

        code.AppendLine($@"end;");
    }

    private static string GetALTypeDefintionBySchema(IOpenApiSchema schema)
    {
        return schema.Type switch
        {
            JsonSchemaType.String => schema.Format switch
            {
                "date" => "Date",
                "date-time" => "DateTime",
                _ => "Text",
            },
            JsonSchemaType.Integer => "Integer",
            JsonSchemaType.Boolean => "Boolean",
            JsonSchemaType.Number => "Decimal",
            _ => throw new ArgumentException(string.Format("schame has unsupporetd typ {0}", schema.Type)),
        };
    }

    private static string EnumLiteral(JsonNode value)
    {
        if (value is JsonValue v)
        {
            return v.GetValueKind() switch
            {
                JsonValueKind.String => $"'{v.GetValue<string>()}'",
                JsonValueKind.Number => v.ToString(),
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                _ => throw new ArgumentException($"Unsupported enum value kind: {value.GetValueKind()}"),
            };
        }
        throw new ArgumentException(string.Format("enum value has unsupporetd type {0}", value.ToJsonString()));
    }
}