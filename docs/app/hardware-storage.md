---
title: Hardware — Storage
description: Browse supported controller files, download evidence and understand MAVLink FTP limitations.
permalink: /app/hardware-storage/
---

The Storage page is a remote file browser. Unlike the Parameters workspace, which reads and writes individual configuration values, Storage accesses files and directories exposed by the controller through MAVLink FTP (File Transfer Protocol). It does not require the controller's storage medium to appear as a removable drive on your computer.

## Availability

The app enables browsing when a vehicle session is active and the vehicle advertises `MAV_PROTOCOL_CAPABILITY_FTP`. If the firmware does not advertise this capability, the page reports that FTP is unavailable. That may be entirely normal for a given Vektor build; the explorer is prepared for firmware that supports microSD or remote file access. A microSD socket alone is not proof of protocol support. An advertised capability also does not guarantee that each virtual location or file operation is implemented.

{% capture box_content %}
Root `/`, Logs `@MAV_LOG` and Parameters `@PARAM` are remote paths requested by the app. Their contents and permissions depend on the firmware. Do not assume that @PARAM is a writable backup directory or that @MAV_LOG contains every event ever reported by the controller.
{% endcapture %}
{% include admonition.html type="info" title="Virtual paths are not necessarily physical directories" body=box_content %}

## Navigation and file list

| Control | Behaviour |
| --- | --- |
| Root | Requests `/`. |
| Logs | Requests `@MAV_LOG`. |
| Parameters | Requests `@PARAM`. |
| Up arrow | Requests the parent of the current path. |
| Path field / Go | Requests the typed remote path. Enter also starts navigation. |
| Refresh | Reads the current directory again. |
| Open | Enters the selected folder; double-tap also opens a folder. |

The list shows Name, Type, Size and Modified. A dash in Modified means no timestamp was supplied. Folder size is not displayed as a file size. The client can request extended directory information with timestamps and fall back to ordinary directory listing when the firmware does not support the extended command. A failed navigation request is not proof that the target directory is empty.

## Download evidence

1. Navigate to the appropriate location and select a file, not a folder.
2. Choose **Download**, select a local destination and review any overwrite prompt.
3. Wait for the transfer result. Compare the local size with the reported remote size if known. Open a copy with a suitable reader when available.
4. Record the remote path, controller identity and time of download with the local file.

Download to a new filename. A failed transfer can leave a partial file or truncate an existing destination. Check the transfer result and compare the file size with the reported remote size.

## Upload, create and delete

**Upload** chooses a local file and requests creation of a file with the same name in the current remote directory, followed by chunked writing. Whether an existing name is accepted or rejected depends on the remote implementation. The operation does not guarantee rollback or a content-hash comparison. The app refreshes the directory after upload.

To create a directory, enter a name in **New folder** and choose **Create**. Check the transfer status and refresh the listing to see whether it was created. To delete, select an entry and choose **Delete**, then confirm by selecting **Delete** again within five seconds for that same path.

{% capture box_content %}
Do not delete logs before preserving the evidence. Do not upload a parameter backup or firmware file into an arbitrary remote location as a substitute for the Parameters import or Firmware update workflows. The remote firmware determines the effect of stored files. The app’s file browser does not establish that a file is safe to remove or replace.
{% endcapture %}
{% include admonition.html type="danger" title="Remote file changes can be destructive" body=box_content %}

## Transfer progress and recovery

The app reports progress in transferred bytes, using a total when known. Only one browser operation is active at a time. **Cancel** requests cancellation of the operation; it is not an undo command. A partly uploaded file may remain on the device. Refresh the directory before deciding how to recover and preserve any file that may contain useful evidence.

**Reset sessions** sends a MAVLink FTP session-reset request to the controller. This can help clear stale file-transfer sessions after a failed transfer. It is not a controller reboot, file deletion or factory reset. Coordinate its use with other clients that might be transferring files. It does not restore partially written file contents.

| Symptom | What to check |
| --- | --- |
| Storage disabled | Vehicle session and advertised FTP capability. |
| Logs or Parameters unavailable | The firmware may not implement the virtual path. Try Root to establish supported browsing. |
| Transfer stops | Communication quality, operation status and destination permissions. Preserve the incomplete file separately. |
| Missing modification time | The firmware may provide only basic directory information. |
| Remote removal rejected | Firmware permissions, directory contents or unavailable operation. Do not circumvent the refusal. |


## Related chapters

- [Collect diagnostic evidence]({{ '/manual/diagnostic-evidence/' | relative_url }})
- [Save your setup]({{ '/manual/save-your-setup/' | relative_url }})
- [Hardware — MAVLink]({{ '/app/hardware-mavlink/' | relative_url }})
