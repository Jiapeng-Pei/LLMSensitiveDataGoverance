# CLI examples

Run from the repository root after a Release build:

```powershell
dotnet run --project CLI -c Release --no-build -- demo
dotnet run --project CLI -c Release --no-build -- classify --content "Contact demo.person@example.com."
dotnet run --project CLI -c Release --no-build -- generate --request .\examples\Requests\public.json
dotnet run --project CLI -c Release --no-build -- evaluate
```

`examples\Requests\restricted.json` intentionally returns exit code 2 and no response content. All sample data is synthetic. See the [CLI reference](../../docs/cli-reference.md) for trust boundaries and options.
