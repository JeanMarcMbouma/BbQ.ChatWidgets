using System.Text.Json;
using System.Text.Json.Nodes;
using BbQ.ChatWidgets.Models;
using BbQ.ChatWidgets.Services;
using Xunit;

namespace BbQ.ChatWidgets.Tests.Services;

public sealed class FormLayoutValidationTests
{
    private static JsonObject Fixture() => JsonNode.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "test-fixtures", "invoice-form-layout.json")))!.AsObject();

    private static WidgetValidationContext Context(bool includeLookup = true)
    {
        var actions = new WidgetActionRegistry();
        actions.RegisterAction(new WidgetActionMetadata("invoice.submit", "Submit invoice", "{}", typeof(object)));
        if (includeLookup)
            actions.RegisterAction(new WidgetActionMetadata("invoice.lookup", "Look up invoice", "{}", typeof(object)));
        return new(new WidgetSchemaCatalogue(new WidgetRegistry()), actions, true);
    }

    [Fact]
    public void OptionalLayoutRoundTripsWithoutChangingLegacyForms()
    {
        var json = Fixture();
        var validator = new DefaultWidgetValidator();
        Assert.True(validator.Validate(JsonSerializer.SerializeToElement(json), Context()).IsValid);
        var form = Assert.IsType<FormWidget>(ChatWidget.FromJson(json.ToJsonString()));
        Assert.Equal("01", form.Layout![1].Rows![1].Value);
        Assert.Equal(new[] { "inline", "keyValue", "stack" }, form.GetLayoutBlocks().Select(block => block.Kind));
        json.Remove("layout");
        Assert.True(validator.Validate(JsonSerializer.SerializeToElement(json), Context()).IsValid);
        var legacy = Assert.IsType<FormWidget>(ChatWidget.FromJson(json.ToJsonString()));
        Assert.Null(legacy.Layout);
        Assert.Equal(new[] { "invoiceNumber", "reference" }, legacy.GetLayoutBlocks().Select(block => block.Field));
        // Layout is an additive wire property, not required on legacy payloads.
        Assert.DoesNotContain("\"layout\"", legacy.ToJson());
    }

    [Fact]
    public void StrictToolSchemaIncludesTheLayout()
    {
        var context = Context();
        var tool = new EmitWidgetsAIFunction(context.Catalogue, (_, _) => ValueTask.CompletedTask, validationContext: context);
        var schema = tool.JsonSchema;
        var form = schema.GetProperty("properties").GetProperty("widgets").GetProperty("items")
            .GetProperty("oneOf").EnumerateArray().Single(branch =>
                branch.GetProperty("properties").GetProperty("type").GetProperty("const").GetString() == "form");
        Assert.True(form.GetProperty("properties").TryGetProperty("layout", out var layout));
        var block = layout.GetProperty("items").GetProperty("properties");
        Assert.Equal("inline", block.GetProperty("kind").GetProperty("enum")[0].GetString());
        Assert.Equal("primary", block.GetProperty("priority").GetProperty("enum")[0].GetString());
    }

    [Theory]
    [InlineData("missingField", "/layout/0/field")]
    [InlineData("duplicateField", "/layout/2/field")]
    [InlineData("omittedField", "/layout")]
    [InlineData("submitAsLookup", "/layout/0/action")]
    [InlineData("passwordLookup", "/layout/0/field")]
    [InlineData("inventedPriority", "/layout/0/priority")]
    [InlineData("unregisteredAction", "/layout/0/action/name")]
    public void RejectsInvalidLayoutBeforeRendering(string scenario, string expectedPath)
    {
        var json = Fixture();
        var layout = json["layout"]!.AsArray();
        switch (scenario)
        {
            case "missingField": layout[0]!["field"] = "notAField"; break;
            case "duplicateField": layout[2]!["field"] = "invoiceNumber"; break;
            case "omittedField": layout.RemoveAt(2); break;
            case "submitAsLookup": layout[0]!["action"]!["name"] = "invoice.submit"; break;
            case "passwordLookup": json["fields"]![0]!["inputType"] = "password"; break;
            case "inventedPriority": layout[0]!["priority"] = "urgent"; break;
        }
        var result = new DefaultWidgetValidator().Validate(JsonSerializer.SerializeToElement(json),
            Context(scenario != "unregisteredAction"));
        Assert.False(result.IsValid);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Path == expectedPath);
    }
}
