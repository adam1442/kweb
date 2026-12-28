# Using the DOM from C#

```csharp
var parsed = HtmlParser.Parse(SourceText.From("<!DOCTYPE html><button id=go>Go</button>"));
var (document, sourceMap) = DomBuilder.FromSyntax(parsed.Root);

Element button = document.QuerySelector("#go")!;
button.AddEventListener<MouseEvent>("click", e => button.ClassList.Toggle("pressed"));
button.DispatchEvent(new MouseEvent("click") { Bubbles = true, Cancelable = true });
```

See the [reference](../reference/dom.md) for what is and is not implemented.
