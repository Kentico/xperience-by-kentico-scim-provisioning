# Usage Guide

## Installation

Add the package to your Xperience by Kentico application:

```powershell
dotnet add package Kentico.Xperience.Labs.ScimProvisioning.Admin
```

The `.Admin` package depends on `Kentico.Xperience.Labs.ScimProvisioning`, so both are installed.

## Registration

Register the services in `Program.cs`:

```csharp
using Kentico.Xperience.Labs.ScimProvisioning;

builder.Services.AddScimProvisioning();
```
