#!/usr/bin/env python3
"""Check package and changelog versions against GitVersion's calculation."""

import os
from pathlib import Path
import re
import sys
import xml.etree.ElementTree as ET


def fail(message):
    print(f"::error::{message}", file=sys.stderr)
    raise SystemExit(1)


def main():
    calculated_text = os.environ.get("CALCULATED_VERSION", "")
    if not re.fullmatch(r"(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)", calculated_text):
        fail(f"GitVersion MajorMinorPatch is not a stable version: {calculated_text!r}.")

    project = ET.parse("src/CredentialProvider.Pass/CredentialProvider.Pass.csproj")
    project_version = project.findtext("./PropertyGroup/Version")
    if project_version != calculated_text:
        fail(
            f"csproj Version is {project_version!r}, but GitVersion calculated "
            f"{calculated_text!r}."
        )

    changelog = Path("CHANGELOG.md").read_text(encoding="utf-8-sig")
    headings = re.findall(r"^## \[([^\]]+)\]", changelog, flags=re.MULTILINE)
    if not headings or headings[0] != "Unreleased":
        fail("CHANGELOG.md must start with an [Unreleased] section.")

    release_heading = headings[1] if len(headings) > 1 else None
    if release_heading is None:
        fail("CHANGELOG.md must contain the next package version after [Unreleased].")
    if release_heading != calculated_text:
        fail(
            f"The latest CHANGELOG.md version is {release_heading!r}, but GitVersion "
            f"calculated {calculated_text!r}."
        )

    print(
        f"Version check passed: csproj={project_version}, "
        f"CHANGELOG={release_heading}, GitVersion={calculated_text}."
    )


if __name__ == "__main__":
    main()
