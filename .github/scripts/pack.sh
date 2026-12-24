#!/usr/bin/env bash
set -euo pipefail

version_args=()
if [[ $# -gt 0 ]]; then
  version_args=(-p:Version="$1")
fi

for project in Grekov Grekov.Abstractions Grekov.Binary Grekov.Providers.Binary Grekov.Providers.FileSystem Grekov.Readers.Abstractions Grekov.Readers.Json Grekov.Readers.Toml Grekov.Readers.Xml Grekov.Readers.Yaml Grekov.Storages.Abstractions Grekov.Storages.EntityFramework Grekov.Storages.InMemory; do
  dotnet pack "Sources/$project/$project.csproj" -c Release -o "${GITHUB_WORKSPACE:-$PWD}/packages" "${version_args[@]}" -p:GeneratePackageOnBuild=false -p:ContinuousIntegrationBuild=true
done
