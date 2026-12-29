"""HTTP klient modu OniBridge."""

import http.client
import json
import os
from pathlib import Path
from typing import Any

from mcp.server.mcpserver.exceptions import ToolError

# Port z registru portů, stejný default má mod (BridgeConfig.cs).
DEFAULT_PORT = 8109
# Mod sám čeká na hlavní vlákno hry nejvýš 10 s.
TIMEOUT_S = 15


class BridgeError(ToolError):
    """Dotaz na hru se nepovedl; text je určený pro volajícího.

    Dědí z ToolError, protože text jiných výjimek MCP server volajícímu skryje.
    """


def _token() -> str:
    """Přečte token, který vytvořil mod. Čte se při každém dotazu, aby šel obnovit bez restartu."""
    path = Path(os.environ["LOCALAPPDATA"]) / "OniBridge" / "token"
    try:
        return path.read_text(encoding="ascii").strip()
    except FileNotFoundError:
        raise BridgeError(
            "Token neexistuje: hra ještě neběžela se zapnutým modem OniBridge."
        ) from None


def call(tool: str, **args: Any) -> Any:
    """Zavolá nástroj modu a vrátí jeho data.

    Args:
        tool: Jméno nástroje v URL (/v1/<tool>).
        args: Parametry nástroje.

    Raises:
        BridgeError: Hra neběží, neodpověděla nebo dotaz odmítla.
    """
    token = _token()
    port = int(os.environ.get("ONIBRIDGE_PORT", DEFAULT_PORT))
    connection = http.client.HTTPConnection("127.0.0.1", port, timeout=TIMEOUT_S)
    try:
        connection.request(
            "POST",
            f"/v1/{tool}",
            body=json.dumps(args).encode(),
            headers={"Authorization": f"Bearer {token}", "Content-Type": "application/json"},
        )
        reply = json.loads(connection.getresponse().read())
    except ConnectionRefusedError:
        raise BridgeError("Hra neběží, nebo v ní není zapnutý mod OniBridge.") from None
    except (OSError, http.client.HTTPException, ValueError) as error:
        raise BridgeError(f"Spojení s hrou selhalo: {error!r}") from error
    finally:
        connection.close()
    if not reply["ok"]:
        raise BridgeError(reply["error"])
    return reply["data"]
