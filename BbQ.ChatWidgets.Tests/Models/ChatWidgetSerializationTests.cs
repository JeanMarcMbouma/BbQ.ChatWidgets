using System.Text.Json;
using System.Text.Json.Serialization;
using BbQ.ChatWidgets.Services;
using BbQ.ChatWidgets.Models;
using Xunit;

namespace BbQ.ChatWidgets.Tests.Models;

/// <summary>
/// Tests for ChatWidget polymorphic serialization and deserialization.
/// </summary>
public class ChatWidgetSerializationTests
{
    [Fact]
    public void GeneratedWidgetContracts_PreserveDiscriminatorAndAllowLocalCustomRegistration()
    {
        var registry = new WidgetRegistry();
        registry.Register(new GeneratedCounterWidget("Counter", "count", 3), "counter");
        var options = Serialization.CreateOptions(registry, WidgetTestJsonContext.Default);

        var widget = Assert.IsType<GeneratedCounterWidget>(JsonSerializer.Deserialize<ChatWidget>(
            """{"type":"unknown","amount":"7","label":"Counter","action":"count","type":"counter"}""", options));
        Assert.Equal(7, widget.Count);

        var button = new ButtonWidget("Go", "go");
        registry.Register(button, "alias");
        using var json = JsonDocument.Parse(JsonSerializer.Serialize<ChatWidget>(button, options));
        Assert.Equal("type", json.RootElement.EnumerateObject().First().Name);
        Assert.Equal("alias", json.RootElement.GetProperty("type").GetString());
    }

    [Fact]
    public void ButtonWidget_SerializesCorrectly()
    {
        // Arrange
        var widget = new ButtonWidget("Click Me", "action_click");
        var json = widget.ToJson();

        // Act
        var deserialized = ChatWidget.FromJson(json);

        // Assert
        Assert.NotNull(deserialized);
        Assert.IsType<ButtonWidget>(deserialized);
        Assert.Equal("Click Me", deserialized.Label);
        Assert.Equal("action_click", deserialized.Action);
        Assert.Equal("button", deserialized.Type);
    }

    [Fact]
    public void CardWidget_SerializesWithAllProperties()
    {
        // Arrange
        var widget = new CardWidget(
            Label: "View Product",
            Action: "view_product",
            Title: "Product Name",
            Description: "A great product",
            ImageUrl: "https://example.com/image.jpg"
        );
        var json = widget.ToJson();

        // Act
        var deserialized = ChatWidget.FromJson(json);

        // Assert
        Assert.NotNull(deserialized);
        Assert.IsType<CardWidget>(deserialized);
        var card = (CardWidget)deserialized;
        Assert.Equal("View Product", card.Label);
        Assert.Equal("Product Name", card.Title);
        Assert.Equal("A great product", card.Description);
        Assert.Equal("https://example.com/image.jpg", card.ImageUrl);
    }

    [Fact]
    public void DropdownWidget_SerializesWithOptions()
    {
        // Arrange
        var options = new[] { "Small", "Medium", "Large" };
        var widget = new DropdownWidget("Select Size", "select_size", options);
        var json = widget.ToJson();

        // Act
        var deserialized = ChatWidget.FromJson(json);

        // Assert
        Assert.NotNull(deserialized);
        Assert.IsType<DropdownWidget>(deserialized);
        var dropdown = (DropdownWidget)deserialized;
        Assert.Equal(3, dropdown.Options.Count);
        Assert.Contains("Medium", dropdown.Options);
    }

    [Fact]
    public void SliderWidget_SerializesWithRange()
    {
        // Arrange
        var widget = new SliderWidget("Volume", "set_volume", Min: 0, Max: 100, Step: 5, Default: 50);
        var json = widget.ToJson();

        // Act
        var deserialized = ChatWidget.FromJson(json);

        // Assert
        Assert.NotNull(deserialized);
        Assert.IsType<SliderWidget>(deserialized);
        var slider = (SliderWidget)deserialized;
        Assert.Equal(0, slider.Min);
        Assert.Equal(100, slider.Max);
        Assert.Equal(5, slider.Step);
        Assert.Equal(50, slider.Default);
    }

    [Fact]
    public void ToggleWidget_SerializesWithDefaultValue()
    {
        // Arrange
        var widget = new ToggleWidget("Enable Notifications", "toggle_notifications", DefaultValue: true);
        var json = widget.ToJson();

        // Act
        var deserialized = ChatWidget.FromJson(json);

        // Assert
        Assert.NotNull(deserialized);
        Assert.IsType<ToggleWidget>(deserialized);
        var toggle = (ToggleWidget)deserialized;
        Assert.True(toggle.DefaultValue);
    }

    [Fact]
    public void InputWidget_SerializesWithPlaceholder()
    {
        // Arrange
        var widget = new InputWidget("Name", "input_name", Placeholder: "Enter your name", MaxLength: 50);
        var json = widget.ToJson();

        // Act
        var deserialized = ChatWidget.FromJson(json);

        // Assert
        Assert.NotNull(deserialized);
        Assert.IsType<InputWidget>(deserialized);
        var input = (InputWidget)deserialized;
        Assert.Equal("Enter your name", input.Placeholder);
        Assert.Equal(50, input.MaxLength);
    }

    [Fact]
    public void FileUploadWidget_SerializesWithConstraints()
    {
        // Arrange
        var widget = new FileUploadWidget("Upload", "upload_file", Accept: ".pdf,.docx", MaxBytes: 5000000);
        var json = widget.ToJson();

        // Act
        var deserialized = ChatWidget.FromJson(json);

        // Assert
        Assert.NotNull(deserialized);
        Assert.IsType<FileUploadWidget>(deserialized);
        var upload = (FileUploadWidget)deserialized;
        Assert.Equal(".pdf,.docx", upload.Accept);
        Assert.Equal(5000000, upload.MaxBytes);
    }

    [Fact]
    public void ThemeSwitcherWidget_SerializesWithThemes()
    {
        // Arrange
        var themes = new[] { "light", "dark", "auto" };
        var widget = new ThemeSwitcherWidget("Choose Theme", "set_theme", themes);
        var json = widget.ToJson();

        // Act
        var deserialized = ChatWidget.FromJson(json);

        // Assert
        Assert.NotNull(deserialized);
        Assert.IsType<ThemeSwitcherWidget>(deserialized);
        var switcher = (ThemeSwitcherWidget)deserialized;
        Assert.Equal(3, switcher.Themes.Count);
        Assert.Contains("dark", switcher.Themes);
        Assert.Equal("themeswitcher", switcher.Type);
    }

    [Fact]
    public void DatePickerWidget_SerializesWithDateRange()
    {
        // Arrange
        var widget = new DatePickerWidget(
            "Select Date",
            "pick_date",
            MinDate: "2024-01-01",
            MaxDate: "2024-12-31"
        );
        var json = widget.ToJson();

        // Act
        var deserialized = ChatWidget.FromJson(json);

        // Assert
        Assert.NotNull(deserialized);
        Assert.IsType<DatePickerWidget>(deserialized);
        var datePicker = (DatePickerWidget)deserialized;
        Assert.Equal("2024-01-01", datePicker.MinDate);
        Assert.Equal("2024-12-31", datePicker.MaxDate);
        Assert.Equal("datepicker", datePicker.Type);
    }

    [Fact]
    public void MultiSelectWidget_SerializesWithOptions()
    {
        // Arrange
        var options = new[] { "Item1", "Item2", "Item3" };
        var widget = new MultiSelectWidget("Select Items", "select_items", options);
        var json = widget.ToJson();

        // Act
        var deserialized = ChatWidget.FromJson(json);

        // Assert
        Assert.NotNull(deserialized);
        Assert.IsType<MultiSelectWidget>(deserialized);
        var multiSelect = (MultiSelectWidget)deserialized;
        Assert.Equal(3, multiSelect.Options.Count);
        Assert.Contains("Item2", multiSelect.Options);
        Assert.Equal("multiselect", multiSelect.Type);
    }

    [Fact]
    public void ProgressBarWidget_SerializesWithProgress()
    {
        // Arrange
        var widget = new ProgressBarWidget(
            "Upload Progress",
            "upload_progress",
            Value: 75,
            Max: 100
        );
        var json = widget.ToJson();

        // Act
        var deserialized = ChatWidget.FromJson(json);

        // Assert
        Assert.NotNull(deserialized);
        Assert.IsType<ProgressBarWidget>(deserialized);
        var progressBar = (ProgressBarWidget)deserialized;
        Assert.Equal(75, progressBar.Value);
        Assert.Equal(100, progressBar.Max);
        Assert.Equal("progressbar", progressBar.Type);
    }

    [Fact]
    public void WidgetList_DeserializesPolymorphically()
    {
        // Arrange
        var widgets = new List<ChatWidget>
        {
            new ButtonWidget("Submit", "submit"),
            new DropdownWidget("Choice", "choose", ["A", "B"]),
            new ToggleWidget("Enable", "enable", true)
        };
        var json = widgets.ToJson();

        // Act
        var deserialized = ChatWidget.ListFromJson(json);

        // Assert
        Assert.NotNull(deserialized);
        Assert.Equal(3, deserialized.Count);
        Assert.IsType<ButtonWidget>(deserialized[0]);
        Assert.IsType<DropdownWidget>(deserialized[1]);
        Assert.IsType<ToggleWidget>(deserialized[2]);
    }

    [Fact]
    public void ImageWidget_SerializesWithImageUrl()
    {
        // Arrange
        var widget = new ImageWidget(
            Label: "Open",
            Action: "open_image",
            ImageUrl: "https://example.com/a.jpg",
            Alt: "Example",
            Width: 320,
            Height: 180);

        var json = widget.ToJson();

        // Act
        var deserialized = ChatWidget.FromJson(json);

        // Assert
        Assert.NotNull(deserialized);
        Assert.IsType<ImageWidget>(deserialized);
        var image = (ImageWidget)deserialized;
        Assert.Equal("https://example.com/a.jpg", image.ImageUrl);
        Assert.Equal("Example", image.Alt);
        Assert.Equal(320, image.Width);
        Assert.Equal(180, image.Height);
        Assert.Equal("image", image.Type);
    }

    [Fact]
    public void ImageCollectionWidget_SerializesWithImages()
    {
        // Arrange
        var widget = new ImageCollectionWidget(
            Label: "Gallery",
            Action: "open_gallery",
            Images: [
                new ImageItem("https://example.com/1.jpg", Alt: "One", Action: "open_1"),
                new ImageItem("https://example.com/2.jpg", Alt: "Two")
            ]);

        var json = widget.ToJson();

        // Act
        var deserialized = ChatWidget.FromJson(json);

        // Assert
        Assert.NotNull(deserialized);
        Assert.IsType<ImageCollectionWidget>(deserialized);
        var gallery = (ImageCollectionWidget)deserialized;
        Assert.Equal(2, gallery.Images.Count);
        Assert.Equal("open_1", gallery.Images[0].Action);
        Assert.Equal("imagecollection", gallery.Type);
    }

    [Fact]
    public void SliderWidget_DeserializesNumbersFromStrings()
    {
        // Arrange - JSON with numbers as strings
        var json = """{"type":"slider","label":"Volume","action":"set_volume","min":"0","max":"100","step":"5","default":"50"}""";

        // Act
        var deserialized = ChatWidget.FromJson(json);

        // Assert
        Assert.NotNull(deserialized);
        Assert.IsType<SliderWidget>(deserialized);
        var slider = (SliderWidget)deserialized;
        Assert.Equal(0, slider.Min);
        Assert.Equal(100, slider.Max);
        Assert.Equal(5, slider.Step);
        Assert.Equal(50, slider.Default);
    }

    [Fact]
    public void ProgressBarWidget_DeserializesNumbersFromStrings()
    {
        // Arrange - JSON with numbers as strings
        var json = """{"type":"progressbar","label":"Upload","action":"upload_progress","value":"75","max":"100"}""";

        // Act
        var deserialized = ChatWidget.FromJson(json);

        // Assert
        Assert.NotNull(deserialized);
        Assert.IsType<ProgressBarWidget>(deserialized);
        var progressBar = (ProgressBarWidget)deserialized;
        Assert.Equal(75, progressBar.Value);
        Assert.Equal(100, progressBar.Max);
    }

    [Fact]
    public void ImageWidget_DeserializesNumbersFromStrings()
    {
        // Arrange - JSON with numbers as strings
        var json = """{"type":"image","label":"View","action":"view_image","imageUrl":"https://example.com/img.jpg","alt":"Test","width":"320","height":"180"}""";

        // Act
        var deserialized = ChatWidget.FromJson(json);

        // Assert
        Assert.NotNull(deserialized);
        Assert.IsType<ImageWidget>(deserialized);
        var image = (ImageWidget)deserialized;
        Assert.Equal(320, image.Width);
        Assert.Equal(180, image.Height);
    }

    [Fact]
    public void InputWidget_DeserializesMaxLengthFromString()
    {
        // Arrange - JSON with maxLength as string
        var json = """{"type":"input","label":"Name","action":"input_name","placeholder":"Enter name","maxLength":"50"}""";

        // Act
        var deserialized = ChatWidget.FromJson(json);

        // Assert
        Assert.NotNull(deserialized);
        Assert.IsType<InputWidget>(deserialized);
        var input = (InputWidget)deserialized;
        Assert.Equal(50, input.MaxLength);
    }

    [Fact]
    public void FileUploadWidget_DeserializesMaxBytesFromString()
    {
        // Arrange - JSON with maxBytes as string (using large value that requires long)
        var json = """{"type":"fileupload","label":"Upload","action":"upload_file","accept":".pdf","maxBytes":"5000000000"}""";

        // Act
        var deserialized = ChatWidget.FromJson(json);

        // Assert
        Assert.NotNull(deserialized);
        Assert.IsType<FileUploadWidget>(deserialized);
        var upload = (FileUploadWidget)deserialized;
        Assert.Equal(5000000000L, upload.MaxBytes);
    }

    [Fact]
    public void SliderWidget_DeserializesNumbersFromNumbers()
    {
        // Arrange - JSON with actual numbers (not strings)
        var json = """{"type":"slider","label":"Volume","action":"set_volume","min":0,"max":100,"step":5,"default":50}""";

        // Act
        var deserialized = ChatWidget.FromJson(json);

        // Assert
        Assert.NotNull(deserialized);
        Assert.IsType<SliderWidget>(deserialized);
        var slider = (SliderWidget)deserialized;
        Assert.Equal(0, slider.Min);
        Assert.Equal(100, slider.Max);
        Assert.Equal(5, slider.Step);
        Assert.Equal(50, slider.Default);
    }

    [Fact]
    public void ProgressBarWidget_DeserializesNumbersFromNumbers()
    {
        // Arrange - JSON with actual numbers (not strings)
        var json = """{"type":"progressbar","label":"Upload","action":"upload_progress","value":75,"max":100}""";

        // Act
        var deserialized = ChatWidget.FromJson(json);

        // Assert
        Assert.NotNull(deserialized);
        Assert.IsType<ProgressBarWidget>(deserialized);
        var progressBar = (ProgressBarWidget)deserialized;
        Assert.Equal(75, progressBar.Value);
        Assert.Equal(100, progressBar.Max);
    }

    [Fact]
    public void ImageWidget_DeserializesNumbersFromNumbers()
    {
        // Arrange - JSON with actual numbers (not strings)
        var json = """{"type":"image","label":"View","action":"view_image","imageUrl":"https://example.com/img.jpg","alt":"Test","width":320,"height":180}""";

        // Act
        var deserialized = ChatWidget.FromJson(json);

        // Assert
        Assert.NotNull(deserialized);
        Assert.IsType<ImageWidget>(deserialized);
        var image = (ImageWidget)deserialized;
        Assert.Equal(320, image.Width);
        Assert.Equal(180, image.Height);
    }

    [Fact]
    public void InputWidget_DeserializesMaxLengthFromNumber()
    {
        // Arrange - JSON with actual number (not string)
        var json = """{"type":"input","label":"Name","action":"input_name","placeholder":"Enter name","maxLength":50}""";

        // Act
        var deserialized = ChatWidget.FromJson(json);

        // Assert
        Assert.NotNull(deserialized);
        Assert.IsType<InputWidget>(deserialized);
        var input = (InputWidget)deserialized;
        Assert.Equal(50, input.MaxLength);
    }

    [Fact]
    public void FileUploadWidget_DeserializesMaxBytesFromNumber()
    {
        // Arrange - JSON with actual number (not string, using large value that requires long)
        var json = """{"type":"fileupload","label":"Upload","action":"upload_file","accept":".pdf","maxBytes":5000000000}""";

        // Act
        var deserialized = ChatWidget.FromJson(json);

        // Assert
        Assert.NotNull(deserialized);
        Assert.IsType<FileUploadWidget>(deserialized);
        var upload = (FileUploadWidget)deserialized;
        Assert.Equal(5000000000L, upload.MaxBytes);
    }
}

internal sealed record GeneratedCounterWidget(string Label, string Action, [property: JsonPropertyName("amount")] int Count)
    : ChatWidget(Label, Action)
{
    public override string Purpose => "Test counter";
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    NumberHandling = JsonNumberHandling.AllowReadingFromString)]
[JsonSerializable(typeof(GeneratedCounterWidget))]
internal partial class WidgetTestJsonContext : JsonSerializerContext;
