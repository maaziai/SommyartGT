# SommyartGT

**NIGERIAN STREET & CIRCUIT RACING EXPERIENCE**

A realistic 3D racing simulator set in fictional Nigerian environments, built in Unity (C#, URP) for Windows PC and Android/iOS, with single-player and local two-player split-screen.

Developer / brand: **Sommyart Imagery**

![SommyartGT logo](Documentation/References/logo-primary.png)

## Status

**Milestone 1 (Project Foundation): in progress.** The repository layout, version-control rules and plans are in place. The Unity project itself has not been created yet; that step needs a machine with Unity installed (see [Environment report](Documentation/ENVIRONMENT_REPORT.md)).

Nothing in this repository is a finished gameplay feature yet.

## Repository layout

| Folder | What goes here |
| --- | --- |
| `Game/` | The Unity project (Assets, Packages, ProjectSettings). Created by Unity Hub in Milestone 1. |
| `Blender/` | Blender source files (`.blend`) and game-ready exports (`Exports/`, GLB or FBX). |
| `Assets/` | Source art that is not yet in Unity: textures, UI art, decals. |
| `GoogleFlow/` | Google Flow prompts and generated references (vehicle turnarounds, environments, cinematics). References only, never used as gameplay geometry. |
| `Audio/` | Source audio: Flow Music soundtracks, engine, environment and effect sounds. |
| `Documentation/` | Plans, development log, dependencies, brand guide, reference images. |
| `Build/` | Local build output (ignored by git). |

## Key documents

- [Milestone 1 plan](Documentation/MILESTONE_1_PLAN.md)
- [Environment report](Documentation/ENVIRONMENT_REPORT.md)
- [Dependencies](Documentation/DEPENDENCIES.md)
- [Asset pipeline](Documentation/ASSET_PIPELINE.md)
- [Brand guide](Documentation/BRAND_GUIDE.md)
- [Development log](Documentation/DEVLOG.md)

## Requirements

- Git and Git LFS (`git lfs install` once per machine)
- Unity Hub with Unity 6.7 LTS (Windows Build Support, Android Build Support; iOS Build Support needs a Mac for final builds)
- Blender (current LTS release; exact version recorded in DEPENDENCIES.md once installed)
