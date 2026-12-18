using static TFaller.ALTools.OpenApiGenerator.Tests.OpenApiHelpers;

namespace TFaller.ALTools.OpenApiGenerator.Tests;

public class GeneratorDateArrayTests
{
    private static string GenerateCode(string format)
    {
        var doc = ParseYamlOpenApiDocument(
            $"""
            openapi: 3.1.0
            info:
              title: Test
              version: 1
            components:
              schemas:
                response:
                  type: object
                  properties:
                    values:
                      type: array
                      items:
                        type: string
                        format: {format}
            """);
        var generator = new Generator { GenerateValidate = true };
        generator.AddComponents(doc.Components!);
        return generator.GetCode();
    }

    [Theory]
    [InlineData("date", "Date")]
    [InlineData("date-time", "DateTime")]
    public void DateArray(string format, string alType)
    {
        var code = GenerateCode(format);

        Assert.Contains($"{alType}Array", code);
        Assert.Contains($"procedure Add(Item: {alType})", code);
        Assert.Contains($"ItemToken.AsValue().As{alType}()", code);
        Assert.DoesNotContain("TextArray", code);
    }
}
