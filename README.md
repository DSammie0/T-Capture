# T-Capture

T-Capture is a responsive Power Apps Canvas application for camera capture, image review, session mock saving, and capture gallery browsing. The provided implementation also includes an Azure Function for production image watermarking.

## Architecture

```text
Power Apps Camera control
  -> capture image payload
  -> Azure Function / HTTP API
  -> ImageSharp decode + permanent T logo composite
  -> JPEG output
  -> Power Automate
  -> SharePoint document library
  -> Dataverse photo metadata (optional)
  -> Gallery
```

The current Canvas app is session-only. It uses an in-memory `colCaptures` collection and 2 representative mock records. Mock saves and mock downloads do not claim SharePoint, Dataverse, durable storage, or permanent backend watermarking.

## Canvas app

The Canvas source is in `chewy-canvas-orange-button/`. It contains:

- `Screen1.pa.yaml` - Home
- `Camera.pa.yaml` - Camera Capture
- `PhotoPreview.pa.yaml` - Review, retake, discard, and save
- `Gallery.pa.yaml` - Gallery and detail
- `App.pa.yaml` - app theme, startup initialization, and mock collection
- `_EditorState.pa.yaml` - screen order

Validation passed for all 6 YAML files. This is static authoring evidence, not rendered-device, camera-permission, or server-round-trip verification.

## T logo asset

`assets/t-capture-logo.svg` is the reusable logo. It is white, uses a circular border and a capital T shape, and has a transparent background.

For SharePoint and Azure integration, store the approved final SVG or raster derivative in an internal asset location and configure the Function to load that exact asset.

## Azure Function

The function accepts `POST /api/watermark` with JSON:

```json
{
  "imageBase64": "data:image/jpeg;base64,/9j/...",
  "captureId": "optional-guid",
  "fileName": "optional-name.jpg"
}
```

It returns:

```json
{
  "imageBase64": "...",
  "contentType": "image/jpeg",
  "width": 4032,
  "height": 3024
}
```

The logo is 5% of source width, at least 40 pixels, with an 1.2%-of-width top-right padding and 85% opacity. JPEG output quality is 92.

ImageSharp 4.1.4 is used to avoid the known advisories associated with 3.1.12. Release deployments require a valid Six Labors community/commercial license key; set `SixLaborsLicenseKey` or `SixLaborsLicenseFile` for the target environment.

### Build and deploy

```powershell
cd src/TCapture.Function
dotnet restore
dotnet build
func azure functionapp publish <FUNCTION_APP_NAME>
```

Create a Function app with .NET 8 and set:

- `TCapture:LogoAssetUrl` - optional approved logo asset URL
- `TCapture:MaxImageBytes` - maximum accepted payload; recommend 20 MB
- `TCapture:WatermarkOpacity` - 0.85

The supplied implementation currently draws the T shape locally and does not load an external SVG. Replace `CreateLogo` with the approved logo asset loader when the SVG package and asset contract are finalized.

## SharePoint

Create a document library such as `T-Capture Photos`.

Recommended folders:

```text
T-Capture Photos/
  YYYY/
    MM/
```

Recommended filename:

```text
T-Capture_YYYYMMDD_HHMMSS_<GUID>.jpg
```

Library columns:

| Column | Type | Required |
|---|---|---|
| PhotographId | Text | Yes |
| Description | Multiple lines of text | No |
| CapturedAt | Date and time | Yes |
| CapturedBy | Person or group | Yes |
| OriginalFileName | Text | Yes |
| ImageFormat | Choice | Yes |
| ImageWidth | Number | Yes |
| ImageHeight | Number | Yes |
| SharePointUrl | Hyperlink | Yes |

The SharePoint connector license cost is generally lower than premium connectors, but verify your organization's Microsoft 365 and Power Platform licensing.

## Dataverse metadata

Dataverse is optional. Create table `tcapture_capture` with:

| Display name | Logical name | Type |
|---|---|---|
| Photograph ID | tcapture_photographid | Text (primary key alternative) |
| Photograph Name | tcapture_name | Text |
| Original File Name | tcapture_originalfilename | Text |
| Captured At | tcapture_capturedat | Date and time |
| Captured By | tcapture_capturedby | User lookup |
| Image Location | tcapture_imagelocation | Text or URL |
| Description | tcapture_description | Multiline text |
| Image Format | tcapture_imageformat | Choice |
| Image Width | tcapture_imagewidth | Whole number |
| Image Height | tcapture_imageheight | Whole number |

Use the GUID text as the stable cross-system ID. Dataverse and custom HTTP connectors can require premium or environment-specific licensing; confirm the target tenant.

## Power Automate

Create an HTTP-triggered or instant flow with these steps:

1. Receive image base64, capture ID, filename, description, captured time, dimensions, and current user from Power Apps.
2. Validate image payload and size.
3. Call `POST https://<function-app>.azurewebsites.net/api/watermark` with function key.
4. Validate HTTP 200 and the returned `imageBase64`, `width`, `height`, and `contentType`.
5. Create the `/YYYY/MM/T-Capture_...jpg` file in SharePoint using `Create file`.
6. If Dataverse is enabled, create `tcapture_capture` after SharePoint file creation succeeds.
7. Return `success`, `imageLocation`, `captureId`, and error details to the app.
8. On any failure, do not return success and return the failed stage plus a safe retry message.

Do not use Notify as the save operation's success evidence. The app must receive and verify the flow's result.

## Canvas integration variables

Create environment variables or app variables for:

- `varTCaptureFunctionUrl`
- `varTCaptureFlowUrl`
- `varSharePointLibraryId`
- `varSharePointLibraryName`
- `varDataverseEnabled`

On Save, call the flow, guard against duplicate submit with `varSaveInProgress`, and only navigate to Gallery after the flow returns success and a stable capture ID.

## Error handling

Implement friendly states for camera permission denied, camera unavailable, capture failure, invalid image format, image processing failure, network loss, SharePoint upload failure, Dataverse failure, retry, and duplicate submit.

## Deployment

1. Configure SharePoint and Dataverse in the target environment.
2. Deploy the Azure Function.
3. Create and test the Power Automate flow.
4. Import or create the custom HTTP environment variables.
5. Publish the Canvas app and grant connector/document permissions.
6. Test rear/front camera switching, permission denial, save failure, retry, download, and gallery refresh on mobile/tablet.

## Repository status

The supplied GitHub URL `https://github.com/DSammie0/T-Capture` could not be cloned because GitHub returned `Repository not found`. The generated delivery folder above is ready to be copied into that repository after access or naming is corrected.
