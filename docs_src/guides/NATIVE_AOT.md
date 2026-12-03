# Source-generated JSON and Native AOT

ChatWidgets uses source-generated JSON metadata for its built-in chat turns, widgets and stream events. If your application adds types, include them in its own generated JSON contracts. This is especially important when JSON reflection is disabled.

## Register the application's types

In your existing ASP.NET Core host, supply the resolver for custom widgets and `JsonTypeInfo<TPayload>` when registering typed actions. See the [NuGet package example](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/BbQ.ChatWidgets/README.md#supply-json-contracts-for-custom-widgets-and-actions) and the [typed actions guide](TYPED_ACTION_HANDLERS.md).

- Put each custom widget and action payload in the application's `JsonSerializerContext`.
- Include explicitly supported runtime types carried through `object` properties, such as custom workflow presentation data.
- For standalone serialization, use `Serialization.CreateOptions(registry, AppJsonContext.Default)` with the same registered widget types.

## Validate your published host

A source-generated contract is not a blanket guarantee that every AI provider, frontend host or optional feature is Native AOT-compatible. Smoke-test the exact combination you ship.

1. Turn off JSON reflection in the host with `<JsonSerializerIsReflectionEnabledByDefault>false</JsonSerializerIsReflectionEnabledByDefault>`. Test the built-in and custom widget round trips and submit a typed action.
2. Publish the intended Native AOT host for its real runtime identifier with `dotnet publish -c Release -r <RID> -p:PublishAot=true` (replace `<RID>`, for example with `linux-x64`). Review any trim or AOT warnings from both the application and its dependencies.
3. Run the published binary and repeat the chat and action checks with your chosen provider and endpoints. Test SSE and custom workflow presentation separately if you ship them.
