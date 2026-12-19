# Third-party assets

Everything else in SommyartGT (cars, track, props, code, UI) is original work made for this
project in Blender and Unity.

## Poly Haven (CC0, public domain)

Licence: https://polyhaven.com/license (CC0 1.0). No attribution is required; we credit them anyway.
Files are stored unmodified under `Game/Assets/_SommyartGT/Art/ThirdParty/PolyHaven/`, as Poly Haven
publishes them (1k JPG maps, 1k and 2k HDR).

| Asset | Used for | Source |
| --- | --- | --- |
| `kloofendal_48d_partly_cloudy_puresky` (HDRI, 2k) | Skybox and sun direction on both circuits | https://polyhaven.com/a/kloofendal_48d_partly_cloudy_puresky |
| `industrial_sunset_02_puresky` (HDRI, 2k) | Sunset sky | https://polyhaven.com/a/industrial_sunset_02_puresky |
| `overcast_soil_puresky` (HDRI, 1k) | Rain and overcast sky | https://polyhaven.com/a/overcast_soil_puresky |
| `qwantani_night_puresky` (HDRI, 1k) | Night sky | https://polyhaven.com/a/qwantani_night_puresky |
| `asphalt_track` (diffuse, normal, roughness) | Photo detail layer over the painted lane texture | https://polyhaven.com/a/asphalt_track |
| `sparse_grass` (diffuse, normal) | Roadside grass on both circuits | https://polyhaven.com/a/sparse_grass |
| `concrete_floor_02` (diffuse, normal, roughness) | Shoulders, bridge concrete | https://polyhaven.com/a/concrete_floor_02 |
| `coast_sand_01` (diffuse, normal, roughness) | Lagoon-side sand | https://polyhaven.com/a/coast_sand_01 |

`T_AsphaltTrack_Detail.png` is generated from `asphalt_track` by `RealTextures.AsphaltDetail()`
(greyscale, centred on mid-grey for URP's detail map).

## Map data (planned)

A real-roads Lagos track will use OpenStreetMap data (ODbL). The game must then show
"Map data © OpenStreetMap contributors" in its credits (https://osmfoundation.org/wiki/Licence_and_Legal_FAQ).

Google Maps, Street View and Google Photorealistic 3D Tiles are **not** used: their terms forbid
extracting, caching or deriving 3D content from them.
