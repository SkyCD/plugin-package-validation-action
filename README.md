[![License](https://img.shields.io/github/license/SkyCD/plugin-package-validation-action?style=flat-square)](LICENSE)
# Plugin package native path validation

This action checks a selected NuGet package for duplicated runtime and native directory segments. Use it for plugins that ship native libraries, after the release workflow has selected and integrity-checked its package.

The runner must have .NET 10 installed. The `package-path` input accepts a `.nupkg` file or a directory containing exactly one `.nupkg`. A malformed path fails the job.

The action does not publish or modify packages.

Choose `paths` for native-path validation, `windows-x64-dependencies` for Image/PDF
dependency manifests, `video-windows-x64` for the Video decoder files, or `image-svgz`
for the Image dependency checks and installed Windows SVG/SVGZ probe. The latter
requires read access to the SkyCD SDK package feed. Set `package-id` for modes that
check a plugin dependency manifest.
