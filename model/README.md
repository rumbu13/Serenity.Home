# model

One JSON file per provider, written by `dotnet run --project src/Serenity.Discover`: everything the source exposes,
described as Things with capabilities (see `docs/model-spec.md`). Committed, so a diff shows what changed in the house.

Discover checks every file against the capability catalog and prints the problems it finds.

To browse the files: `dotnet run --project src/Serenity.Discover -- --browse`, then open `artifacts/discover/model.html`.
