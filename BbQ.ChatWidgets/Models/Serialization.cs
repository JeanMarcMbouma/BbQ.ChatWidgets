using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using BbQ.ChatWidgets.Abstractions;
using BbQ.ChatWidgets.Services;

namespace BbQ.ChatWidgets.Models;

/// <summary>
/// Provides centralized JSON serialization configuration for BbQ ChatWidgets.
/// </summary>
/// <remarks>
/// This static class defines the JSON serialization options used throughout the library.
/// It ensures consistent JSON formatting for:
/// - Widget definitions (including custom widgets)
/// - Chat messages
/// - API requests and responses
/// - Structured AI responses
/// 
/// Configuration:
/// - PropertyNamingPolicy: camelCase (standard for APIs and JavaScript)
/// - WriteIndented: false (compact JSON for network efficiency)
/// - NumberHandling: AllowReadingFromString (enables number deserialization from JSON string values)
/// - Support for custom widget types via ICustomWidgetRegistry
/// </remarks>
public static class Serialization
{
    private static JsonSerializerOptions current = CreateSharedOptions(new WidgetRegistry(), null);

    /// <summary>
    /// Sets the custom widget registry for custom widget deserialization support.
    /// </summary>
    /// <remarks>
    /// This is set automatically when AddCustomWidgetSupport is called in dependency injection.
    /// The registry allows deserializing custom widget types defined outside the library.
    /// </remarks>
    public static void SetCustomWidgetRegistry(IWidgetRegistry registry) =>
        SetCustomWidgetRegistry(registry, null);

    /// <summary>Sets the registry and optional source-generated contracts for custom widgets.</summary>
    /// <param name="registry">The registry used to resolve widget discriminators.</param>
    /// <param name="customResolver">A resolver supplying contracts for application-defined types.</param>
    public static void SetCustomWidgetRegistry(IWidgetRegistry registry, IJsonTypeInfoResolver? customResolver) =>
        Volatile.Write(ref current, CreateSharedOptions(registry, customResolver));

    /// <summary>
    /// Gets the default JSON serializer options used by BbQ ChatWidgets.
    /// </summary>
    /// <remarks>
    /// Each call returns a mutable options instance with consistent settings
    /// for callers. It uses:
    /// - camelCase for property names (e.g., "message" instead of "Message")
    /// - Non-indented output for efficiency
    /// - Support for polymorphic type serialization
    /// - Support for custom widget types (if registry is set)
    /// - Number from string deserialization (allows reading numbers from JSON string values)
    /// 
    /// Note: The AllowReadingFromString setting applies to all numeric properties across the library,
    /// including ChatWidget properties, DTOs (UserMessageDto, WidgetActionDto), and custom payload types
    /// used in action handlers. This improves interoperability with JavaScript clients and external APIs
    /// that may send numbers as strings, but makes numeric validation more permissive throughout.
    /// </remarks>
    public static JsonSerializerOptions Default => new(Current);

    internal static JsonSerializerOptions Current => Volatile.Read(ref current);

    internal static JsonTypeInfo<T> GetContract<T>() => (JsonTypeInfo<T>)Current.GetTypeInfo(typeof(T));

    /// <summary>Creates configurable JSON options for the given widget registry.</summary>
    /// <param name="registry">The registry used to resolve widget discriminators.</param>
    /// <param name="customResolver">A resolver supplying contracts for application-defined types.</param>
    /// <returns>A mutable options instance.</returns>
    public static JsonSerializerOptions CreateOptions(IWidgetRegistry registry, IJsonTypeInfoResolver? customResolver = null)
    {
        ArgumentNullException.ThrowIfNull(registry);

        IJsonTypeInfoResolver resolver = WidgetJsonContext.Default;
        if (customResolver is not null)
            resolver = JsonTypeInfoResolver.Combine(customResolver, resolver);
        if (System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported && JsonSerializer.IsReflectionEnabledByDefault)
            resolver = AddReflectionResolver(resolver);

        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            NumberHandling = JsonNumberHandling.AllowReadingFromString,
            TypeInfoResolver = resolver
        };
        options.Converters.Add(new ChatWidgetConverter(registry));
        return options;
    }

    private static IJsonTypeInfoResolver AddReflectionResolver(IJsonTypeInfoResolver resolver) =>
        JsonTypeInfoResolver.Combine(resolver, new DefaultJsonTypeInfoResolver());

    private static JsonSerializerOptions CreateSharedOptions(IWidgetRegistry registry, IJsonTypeInfoResolver? customResolver)
    {
        var options = CreateOptions(registry, customResolver);
        options.MakeReadOnly();
        return options;
    }
}
