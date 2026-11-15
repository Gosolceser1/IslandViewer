r"""Verify one Anno 117 RenderDoc capture and list its water events.

Run through RenderDoc's bundled Python:

    $env:RD_CAPTURE = '<path>.rdc'
    $env:RD_OUT     = '<path>.verify.txt'
    & 'C:\Program Files\RenderDoc\qrenderdoc.exe' --python tools\rdc\anno117\verify_capture.py

The script opens the capture for replay, walks every action, and writes:
  - capture identity (API, driver, frame count),
  - every event whose name or marker contains water/ocean/surf/river/foam/reflection,
  - per-action counts by type.

RD_OUT defaults to <capture>.verify.txt. Exit code 0 on success; the process always exits with
os._exit so qrenderdoc never opens its UI.
"""
import os

import renderdoc as rd

CAPTURE = os.environ.get("RD_CAPTURE", "")
OUT = os.environ.get("RD_OUT", "") or (CAPTURE + ".verify.txt")
WATER_WORDS = ("water", "ocean", "surf", "river", "foam", "reflection", "wave")

lines = []


def write(text):
    lines.append(text)


def flush():
    with open(OUT, "w", encoding="utf-8") as handle:
        handle.write("\n".join(lines) + "\n")


def walk(actions, structured, depth, rows):
    for action in actions:
        name = action.GetName(structured)
        rows.append((action.eventId, depth, name, action.flags))
        walk(action.children, structured, depth + 1, rows)


def main():
    if not CAPTURE:
        write("RD_CAPTURE is not set")
        flush()
        os._exit(2)
    write("capture: " + CAPTURE)
    capture = rd.OpenCaptureFile()
    result = capture.OpenFile(CAPTURE, "", None)
    write("open: " + str(result))
    if result != rd.ResultCode.Succeeded:
        flush()
        os._exit(1)

    write("driver: " + capture.DriverName())
    replay_result, controller = capture.OpenCapture(rd.ReplayOptions(), None)
    write("replay: " + str(replay_result))
    if replay_result != rd.ResultCode.Succeeded:
        capture.Shutdown()
        flush()
        os._exit(1)

    try:
        properties = controller.GetAPIProperties()
        write("api: " + str(properties.pipelineType))
        structured = controller.GetStructuredFile()
        rows = []
        walk(controller.GetRootActions(), structured, 0, rows)
        write("events: " + str(len(rows)))

        by_type = {}
        for _, _, _, flags in rows:
            key = str(flags)
            by_type[key] = by_type.get(key, 0) + 1
        write("event types:")
        for key in sorted(by_type):
            write("  " + key + ": " + str(by_type[key]))

        water = [row for row in rows if any(word in row[2].lower() for word in WATER_WORDS)]
        write("water events: " + str(len(water)))
        for event_id, depth, name, flags in water:
            write("  eid=%d depth=%d flags=%s %s" % (event_id, depth, str(flags), name))

        markers = []
        write("top-level markers:")
        for action in controller.GetRootActions():
            if action.children:
                write("  " + action.GetName(structured) + " (" + str(len(action.children)) + " children)")
    finally:
        controller.Shutdown()
        capture.Shutdown()

    flush()
    os._exit(0)


main()
