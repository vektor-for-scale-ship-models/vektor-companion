---
title: Hardware — GPS
description: Interpret receiver fixes, motion, accuracy and the fused vessel position.
permalink: /app/hardware-gps/
---

The GPS tab separates the receiver report (GPS_RAW_INT) from the navigation estimate (GLOBAL_POSITION_INT). A raw receiver fix is evidence of satellite navigation; the fused position is the controller's estimate after processing available observations. The two need not agree exactly, even when everything is working normally.

<figure class="manual-figure">
  <a href="{{ '/assets/images/hardware-gps.png' | relative_url }}"><img src="{{ '/assets/images/hardware-gps.png' | relative_url }}" alt="GPS tab with No GPS and zero satellites above separate fused-position and accuracy panels" width="1480" height="870" loading="lazy"></a>
  <figcaption>The bench controller reported No GPS and zero satellites. The fused-position panel and accuracy fields appear separately below the receiver readings.</figcaption>
</figure>

## Receiver readings

| Field | Interpretation |
| --- | --- |
| Fix | Receiver-reported fix type. A 2D fix provides horizontal position; a 3D fix also estimates altitude. Higher fix types describe supported augmentation or RTK states. |
| Satellites | Reported number of satellites; Unknown means the count is not supplied. A high count alone does not establish accuracy. |
| Latitude / Longitude | Geographical coordinates in decimal degrees, displayed for a fix type of at least 2. |
| Altitude MSL | Height relative to mean sea level in metres. |
| Ellipsoid altitude | Height relative to the reference ellipsoid, if reported. Not directly interchangeable with MSL height. |
| Ground speed | Speed across the ground in m/s, not speed through the water. |
| Course over ground | Direction of movement, in degrees. Unreliable as a heading substitute at low speed. |
| HDOP / VDOP | Dimensionless dilution-of-precision measures relating to satellite geometry, not an error distance in metres. |
| Horizontal / vertical accuracy | Receiver-reported estimates in metres when the corresponding extension fields are available. |
| Speed accuracy | Reported uncertainty in m/s. |
| Heading accuracy / GPS yaw | Optional receiver fields; do not assume ordinary single-antenna GPS supplies a usable stationary heading. |
| Timestamp | Time reported in the message, which may represent boot-relative time or an epoch timestamp. Not necessarily the shore computer's receipt time. |

The displayed fix names are No GPS (0), No fix (1), 2D fix (2), 3D fix (3), DGPS (4), RTK float (5), RTK fixed (6), Static (7) and PPP (8). RTK float and fixed describe different solution states; neither removes the need to inspect actual accuracy and estimator readiness.

A seven-decimal-place coordinate is a presentation format, not a guarantee of centimetre accuracy. Look at fix type, accuracy, stationary drift and message receipt together. A position that moves while the model remains stationary may reflect measurement uncertainty rather than physical movement.

## Fused position and motion

The navigation estimate displays latitude, longitude, MSL and relative altitude, north/east/down velocity, calculated horizontal ground speed and heading. Horizontal speed is calculated from the north and east components. A model moving at 0.3 m/s north and 0.4 m/s east has a horizontal speed of 0.5 m/s, irrespective of where its bow points.

The fused position is used by the DP workspace. A displayed fused coordinate alone does not establish that the estimator regards it as usable for station keeping. Check EKF Status and the navigation supervisor as well.

{% capture callout %}
A GPS receiver can provide fresh coordinates while absolute EKF position, heading or velocity remains invalid. Heading Hold and Full DP have separate readiness requirements.
{% endcapture %}
{% include admonition.html type="info" title="A fix is not a navigation enable" body=callout %}

## Check a GPS installation

Take the model outdoors with a clear view of the sky and keep the propulsion system safe. Wait for a suitable fix, then watch the receiver and fused positions with the model stationary. Check their actual update rates in Overview or the MAVLink inspector. Move the boat a known short distance and check whether the readings respond sensibly. Do not expect the map to resolve tiny movements reliably if their size is comparable to the measurement uncertainty.

| Symptom | Investigate |
| --- | --- |
| No receiver report | GPS supply, wiring, serial role, device support and message delivery. |
| Reports but no fix | Antenna view, interference, receiver setup and acquisition. |
| Good raw fix but invalid fused position | EKF flags, estimator initialization and sensor alignment. |
| GPS course changes while stationary | Low-speed course uncertainty. Use valid heading instead. |
| Values look frozen | Verify recent GPS_RAW_INT and GLOBAL_POSITION_INT packets separately. |


## Related chapters

- [Connect and check a GPS receiver]({{ '/manual/gps/' | relative_url }})
- [Navigation sensors and position estimation]({{ '/manual/navigation-sensors/' | relative_url }})
- [IMU / Attitude and EKF Status]({{ '/app/hardware-imu/' | relative_url }})
