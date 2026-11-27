# A scripted second player for testing VITA's LAN multiplayer. It listens for the game's position packets, stands 2.5 m beside
# the player it hears, and sends its own position ten times a second, exactly as a second copy of the game would.
import socket, time, sys, os
out = sys.argv[1]; minutes = float(sys.argv[2]) if len(sys.argv) > 2 else 14
s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM); s.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1); s.setsockopt(socket.SOL_SOCKET, socket.SO_BROADCAST, 1)
s.bind(("", 47777)); s.settimeout(0.05)
got = 0; sent = 0; last = None; names = set(); t0 = time.time(); nxt = 0
while time.time() - t0 < minutes * 60:
    try:
        d, _ = s.recvfrom(2048); p = d.decode("utf-8", "ignore").split("|")
        if len(p) >= 7 and p[0] == "VITA1" and p[1] != "PYTEST01": got += 1; names.add(p[2]); last = (float(p[3]), float(p[4]), float(p[5]))
    except socket.timeout: pass
    except Exception: pass
    if last and time.time() >= nxt:
        nxt = time.time() + 0.1
        try: s.sendto(("VITA1|PYTEST01|Second Player|%.2f|%.2f|%.2f|270" % (last[0] + 2.5, last[1], last[2])).encode(), ("255.255.255.255", 47777)); sent += 1
        except Exception: pass
        if sent % 20 == 0: open(out, "w").write("packets heard from the game %d\npackets sent as second player %d\ngame player names %s\nlast game position %s\n" % (got, sent, sorted(names), last))
open(out, "a").write("finished\n")
