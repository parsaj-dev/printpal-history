#!/usr/bin/env bash
# Local dev helper: run the .NET 10 SDK from nixpkgs (no global install needed).
exec nix shell nixpkgs#dotnet-sdk_10 -c dotnet "$@"
