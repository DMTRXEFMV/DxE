"""Optional local read-only kRPC bridge for TaktDex. Requires Python 3 and krpc."""
import json
import math
import os
from pathlib import Path
import time
import krpc


def marker(velocity):
    x, y, z = velocity
    if math.hypot(x, y, z) < 0.1:
        return [180, 180]
    return [math.degrees(math.atan2(x, y)), math.degrees(math.atan2(-z, math.hypot(x, y)))]


def read(space):
    vessel = space.active_vessel
    orbit = vessel.orbit
    flight = vessel.flight()
    resources = vessel.resources
    capacity = resources.max("LiquidFuel")
    fuel = 100 * resources.amount("LiquidFuel") / capacity if capacity else -999999
    ap = orbit.apoapsis_altitude / 1000
    data = [1, flight.mean_altitude / 1000, flight.speed,
            ap if math.isfinite(ap) else -999999, orbit.periapsis_altitude / 1000,
            fuel, flight.pitch, -flight.vertical_speed, flight.latitude,
            flight.heading, flight.roll, flight.longitude]
    frame = vessel.reference_frame
    for ref in (orbit.body.reference_frame, orbit.body.non_rotating_reference_frame):
        data.extend(marker(space.transform_direction(vessel.velocity(ref), ref, frame)))
    target = space.target_vessel
    data.extend(marker(target.position(frame)) if target else [180, 180])
    data.append(orbit.true_anomaly)
    nodes = vessel.control.nodes
    data.extend(marker(nodes[0].remaining_burn_vector(frame)) if nodes else [180, 180])
    return data


def main():
    dst = Path(os.environ["LOCALAPPDATA"]) / "DxE" / "telemetry.json"
    dst.parent.mkdir(parents=True, exist_ok=True)
    tmp = dst.with_suffix(".ksp.tmp")
    with krpc.connect(name="TaktDex", address="127.0.0.1") as conn:
        while True:
            try:
                tmp.write_text(json.dumps(read(conn.space_center), allow_nan=False), encoding="ascii")
                tmp.replace(dst)
                time.sleep(0.1)
            except (OSError, ValueError, krpc.error.RPCError) as exc:
                print(exc)
                time.sleep(1)


if __name__ == "__main__":
    main()
