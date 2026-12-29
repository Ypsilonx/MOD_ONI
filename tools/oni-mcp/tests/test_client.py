"""Testy klienta bez hry."""

import json
import threading
from http.server import BaseHTTPRequestHandler, HTTPServer

import pytest

from oni_mcp import client


@pytest.fixture
def token(tmp_path, monkeypatch):
    """Token v dočasném profilu místo skutečného."""
    (tmp_path / "OniBridge").mkdir()
    (tmp_path / "OniBridge" / "token").write_text("abc\n", encoding="ascii")
    monkeypatch.setenv("LOCALAPPDATA", str(tmp_path))


def test_reply_and_game_error(token, monkeypatch):
    """Chrání: ztrátu chybové hlášky hry (HTTP 400) a rozbitou diakritiku nebo token v dotazu."""

    class Handler(BaseHTTPRequestHandler):
        def do_POST(self):
            args = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
            ok = self.headers["Authorization"] == "Bearer abc" and args == {"x": 1}
            reply = {"ok": True, "data": "Dlaždice"} if ok else {"ok": False, "error": "Neznámá budova"}
            self.send_response(200 if ok else 400)
            self.end_headers()
            self.wfile.write(json.dumps(reply, ensure_ascii=False).encode())

        def log_message(self, *args):
            pass

    with HTTPServer(("127.0.0.1", 0), Handler) as server:
        monkeypatch.setenv("ONIBRIDGE_PORT", str(server.server_port))
        threading.Thread(target=server.serve_forever, daemon=True).start()
        assert client.call("t", x=1) == "Dlaždice"
        with pytest.raises(client.BridgeError, match="Neznámá budova"):
            client.call("t", x=2)
        server.shutdown()


def test_game_not_running(token, monkeypatch):
    """Chrání: nesrozumitelnou výjimku místo hlášky, když hra neběží."""
    with HTTPServer(("127.0.0.1", 0), BaseHTTPRequestHandler) as server:
        free_port = server.server_port
    monkeypatch.setenv("ONIBRIDGE_PORT", str(free_port))
    with pytest.raises(client.BridgeError, match="Hra neběží"):
        client.call("game_status")
