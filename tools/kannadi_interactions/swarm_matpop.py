"""Read sampled X/Z frames from MATPOP01 and MATPOP02 generated swarm recordings.

The layout follows PopulationRecording.cs and tools/unpack_population.py
from the November recording build (3f250995). The browser only needs X/Z.
"""

from io import BytesIO
import math
import struct
import zlib


FRAME = struct.Struct("<iiqi")
FOOTER = struct.Struct("<qqqqq")
INTEGER = struct.Struct("<i")
POSE = struct.Struct("<ifff")
PACKED_INDEX = struct.Struct("<qiiqi")
BLOCK_LENGTHS = struct.Struct("<ii")
UNIX_TICKS = 621355968000000000
MAX_BLOCK = 64 * 1024**2


def exact(source, size):
    data = source.read(size)
    if len(data) != size:
        raise ValueError("Truncated population stream")
    return data


def skip_string(source, end):
    size = 0
    for shift in range(0, 35, 7):
        byte = exact(source, 1)[0]
        size |= (byte & 127) << shift
        if byte < 128:
            if size > end - source.tell():
                raise ValueError("Population string exceeds its record")
            source.seek(size, 1)
            return
    raise ValueError("Invalid population string length")


def frame_positions(body, count, identity_count):
    data = BytesIO(body)
    end = len(body)
    for _ in range(3):
        skip_string(data, end)
    exact(data, 12)  # frame-wide scale
    points = []
    for _ in range(count):
        identity, x, _, z = POSE.unpack(exact(data, POSE.size))
        if identity < 0 or identity_count is not None and identity >= identity_count:
            raise ValueError("Unknown population identity")
        exact(data, 12)  # rotation
        animation = exact(data, 1)[0]
        if animation == 1:
            exact(data, 17)
        elif animation == 2:
            exact(data, 8)
        elif animation == 3:
            skip_string(data, end)
        elif animation:
            raise ValueError("Unknown population animation format")
        scale = exact(data, 1)[0]
        if scale == 1:
            exact(data, 12)
        elif scale:
            raise ValueError("Unknown population scale format")
        if math.isfinite(x) and math.isfinite(z):
            points.extend((x, z))
    if data.tell() != end:
        raise ValueError("Population samples differ from their recorded frame length")
    return points


def sampled_packed_positions(source, first_frame, identity_at, index_at, totals, count, time_slot):
    frames, rows, first_ticks, last_ticks = totals
    source.seek(index_at)
    directory = exact(source, frames * PACKED_INDEX.size)
    selected = {}
    seen_rows = 0
    earliest = latest = None
    for location in PACKED_INDEX.iter_unpack(directory):
        block_start, offset, _, ticks, agents = location
        if not first_frame <= block_start < identity_at or not 0 <= offset < MAX_BLOCK or agents < 0:
            raise ValueError("Invalid packed population directory")
        seen_rows += agents
        earliest = ticks if earliest is None else min(earliest, ticks)
        latest = ticks if latest is None else max(latest, ticks)
        time = (ticks - UNIX_TICKS) / 10_000_000
        slot = time_slot(time)
        if slot is not None and (slot not in selected or ticks >= selected[slot][3]):
            selected[slot] = location
    if (seen_rows, earliest or 0, latest or 0) != (rows, first_ticks, last_ticks):
        raise ValueError("Population directory differs from the recorded footer")

    active = None
    for start, offset, unity_frame, ticks, agents in sorted(selected.values()):
        if active != start:
            source.seek(start)
            raw_size, stored_size = BLOCK_LENGTHS.unpack(exact(source, BLOCK_LENGTHS.size))
            if not (35 <= raw_size <= MAX_BLOCK and
                    0 < stored_size <= min(MAX_BLOCK + 1024**2, identity_at - source.tell())):
                raise ValueError("Invalid packed population block lengths")
            decoder = zlib.decompressobj(wbits=31)
            try:
                payload = decoder.decompress(exact(source, stored_size), raw_size + 1)
            except zlib.error as error:
                raise ValueError("Corrupt packed population block") from error
            if len(payload) != raw_size or not decoder.eof or decoder.unused_data:
                raise ValueError("Packed population block differs from its stored length")
            active = start
        if offset + FRAME.size > len(payload):
            raise ValueError("Population frame lies outside its packed block")
        size, frame, recorded, population = FRAME.unpack_from(payload, offset)
        end = offset + size + 4
        if ((frame, recorded, population) != (unity_frame, ticks, agents) or not 31 <= size <= MAX_BLOCK or
                end > len(payload) or agents > (size-31)//30):
            raise ValueError("Population frame differs from its directory")
        yield (ticks - UNIX_TICKS) / 10_000_000, frame_positions(payload[offset + FRAME.size:end], agents, count)


def sampled_packed_prefix(source, first_frame, end, time_slot):
    """Recover positions from complete gzip blocks before an interrupted write."""
    source.seek(first_frame)
    while source.tell()+BLOCK_LENGTHS.size <= end:
        raw_size, stored_size = BLOCK_LENGTHS.unpack(exact(source,BLOCK_LENGTHS.size))
        if not (35 <= raw_size <= MAX_BLOCK and 0 < stored_size <= min(MAX_BLOCK+1024**2, end-source.tell())):
            return
        decoder = zlib.decompressobj(wbits=31)
        try:
            payload = decoder.decompress(exact(source,stored_size),raw_size+1)
        except zlib.error:
            return
        if len(payload) != raw_size or not decoder.eof or decoder.unused_data:
            return
        offset, selected = 0, {}
        while offset+FRAME.size <= len(payload):
            size, _, ticks, agents = FRAME.unpack_from(payload,offset)
            frame_end = offset+size+4
            if not 31 <= size <= MAX_BLOCK or frame_end > len(payload) or not 0 <= agents <= (size-31)//30:
                return
            time = (ticks-UNIX_TICKS)/10_000_000
            slot = time_slot(time)
            if slot is not None and (slot not in selected or ticks >= selected[slot][0]):
                selected[slot] = (ticks,time,offset+FRAME.size,frame_end,agents)
            offset = frame_end
        if offset != len(payload):
            return
        try:
            decoded = [(time,frame_positions(payload[start:stop],agents,None))
                       for _,time,start,stop,agents in selected.values()]
        except ValueError:
            return
        yield from decoded


def sampled_positions(source, time_slot, intersects=None, *, recover_unfinished=False):
    """Keep the last actual population frame in each requested replay bin."""
    footer_at = source.seek(0, 2) - 48
    if footer_at < 12:
        raise ValueError("Missing population header or footer")
    source.seek(0)
    magic = exact(source, 8)
    if magic not in {b"MATPOP01", b"MATPOP02"} or INTEGER.unpack(exact(source, 4))[0] != 0:
        raise ValueError("Unsupported generated swarm stream layout")
    packed = magic == b"MATPOP02"
    skip_string(source, footer_at)
    first_frame = source.tell()
    source.seek(footer_at)
    if exact(source, 8) != (b"MATEND02" if packed else b"MATEND01"):
        if packed and recover_unfinished:
            yield from sampled_packed_prefix(source,first_frame,footer_at+48,time_slot)
            return
        raise ValueError("Missing finalized population footer")
    identity_at, frames, rows, first_ticks, last_ticks = FOOTER.unpack(exact(source, FOOTER.size))
    index_at = footer_at - frames * PACKED_INDEX.size if packed else footer_at
    if not first_frame <= identity_at <= index_at - 4 or min(frames, rows, first_ticks) < 0 or last_ticks < first_ticks:
        raise ValueError("Invalid population identity table offset")
    if intersects is not None and (not frames or not intersects(
        (first_ticks - UNIX_TICKS) / 10_000_000, (last_ticks - UNIX_TICKS) / 10_000_000
    )):
        return
    source.seek(identity_at)
    count, = INTEGER.unpack(exact(source, 4))
    if not 0 <= count <= (index_at - source.tell()) // 6:
        raise ValueError("Invalid population identity count")
    for _ in range(count):
        exact(source, 4)
        skip_string(source, index_at)
        skip_string(source, index_at)
    if source.tell() != index_at:
        raise ValueError("Invalid population identity table length")
    if packed:
        yield from sampled_packed_positions(source, first_frame, identity_at, index_at,
                                           (frames, rows, first_ticks, last_ticks), count, time_slot)
        return

    selected = {}
    seen_frames = seen_rows = 0
    earliest = latest = None
    source.seek(first_frame)
    while source.tell() < identity_at:
        size, _, ticks, agents = FRAME.unpack(exact(source, FRAME.size))
        frame_start = source.tell()
        frame_end = frame_start + size - 16
        if frame_end > identity_at or not 31 <= size <= 64 * 1024**2 or not 0 <= agents <= (size - 31)//30:
            raise ValueError("Invalid population frame size or row count")
        seen_frames += 1
        seen_rows += agents
        earliest = ticks if earliest is None else min(earliest, ticks)
        latest = ticks if latest is None else max(latest, ticks)
        time = (ticks - UNIX_TICKS) / 10_000_000
        slot = time_slot(time)
        if slot is not None and (slot not in selected or ticks >= selected[slot][0]):
            selected[slot] = ticks, time, frame_start, frame_end, agents
        source.seek(frame_end)
    if (seen_frames, seen_rows, earliest or 0, latest or 0) != (frames, rows, first_ticks, last_ticks):
        raise ValueError("Population totals differ from the recorded footer")

    for _, time, start, end, agents in sorted(selected.values(), key=lambda row: row[2]):
        source.seek(start)
        yield time, frame_positions(exact(source, end - start), agents, count)
