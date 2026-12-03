# Plugin package native path validation

This action checks a selected NuGet package for duplicated runtime and native directory segments. Use it for plugins that ship native libraries, after the release workflow has selected and integrity-checked its package.

The runner must have .NET 10 installed. The `package-path` input accepts a `.nupkg` file or a directory containing exactly one `.nupkg`. A malformed path fails the job.

The action does not publish or modify packages.
