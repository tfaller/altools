using System;
using System.Text.RegularExpressions;
using static TFaller.ALTools.OpenApiGenerator.Tests.OpenApiHelpers;

namespace TFaller.ALTools.OpenApiGenerator.Tests;

public class GeneratorValidatePerPropTests
{
    private static string GenerateCode(Action<Generator>? configure = null)
    {
        var doc = ParseYamlOpenApiDocument(
            """
            openapi: 3.1.0
            info:
              title: Test
              version: 1
            components:
              schemas:
                response:
                  type: object
                  properties:
                    name:
                      type: string
                    child:
                      $ref: '#/components/schemas/child'
                child:
                  type: object
                  properties:
                    id:
                      type: integer
            """);
        var generator = new Generator { GenerateValidate = true };
        configure?.Invoke(generator);
        generator.AddComponents(doc.Components!);
        return generator.GetCode();
    }

    private static bool IsLocal(string code, string procedure) =>
        Regex.IsMatch(code, $@"local\s+procedure\s+{procedure}\(");

    private static bool IsGlobal(string code, string procedure) =>
        Regex.IsMatch(code, $@"(?<!local\s+)procedure\s+{procedure}\(");

    [Fact]
    public void Default_PropValidateIsNotLocal()
    {
        var code = GenerateCode();

        Assert.True(IsGlobal(code, "ValidateName"));
        Assert.True(IsGlobal(code, "ValidateChild"));
        Assert.False(IsLocal(code, "ValidateName"));
        Assert.False(IsLocal(code, "ValidateChild"));
    }

    [Fact]
    public void True_PropValidateIsNotLocal()
    {
        var code = GenerateCode(g => g.GenerateValidatePerProp = true);

        Assert.True(IsGlobal(code, "ValidateName"));
        Assert.True(IsGlobal(code, "ValidateChild"));
    }

    [Fact]
    public void False_PropValidateIsLocal()
    {
        var code = GenerateCode(g => g.GenerateValidatePerProp = false);

        Assert.True(IsLocal(code, "ValidateName"));
        Assert.True(IsLocal(code, "ValidateChild"));
        Assert.False(IsGlobal(code, "ValidateName"));
        Assert.False(IsGlobal(code, "ValidateChild"));
    }

    [Fact]
    public void False_ObjectValidateStaysPublic()
    {
        var code = GenerateCode(g => g.GenerateValidatePerProp = false);

        Assert.Contains("procedure Validate(): Text", code);
        Assert.DoesNotContain("local procedure Validate(", code);
    }
}
