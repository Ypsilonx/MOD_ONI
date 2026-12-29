"""Nástroje MCP nad běžící hrou: čtení stavu, kreslení plánu a hráčem povolené zásahy."""

from typing import Any, Literal

from mcp.server.mcpserver import MCPServer
from pydantic import BaseModel, Field

from oni_mcp.client import call

mcp = MCPServer(
    "oni",
    instructions=(
        "Živá data z běžící hry Oxygen Not Included a plán stavby nakreslený přes hru. Staví hráč. "
        "Nástroje learn_skill, set_job_priority, set_research a set_schedule mění kolonii: volej je až poté, co hráč "
        "odsouhlasil konkrétní seznam změn, a jen co je v něm. Zásahy musí hráč povolit i tlačítkem ve hře. "
        "Souřadnice x, y jsou políčka hry, y roste nahoru. Hráči místa neposílej jako souřadnice: "
        "ukaž je přes show_plan nebo focus_camera a popiš je podle toho, co je kolem."
    ),
)

Orientation = Literal["Neutral", "R90", "R180", "R270", "FlipH", "FlipV"]


@mcp.tool()
def game_status() -> dict[str, Any]:
    """Stav hry: načtená kolonie, cyklus, pauza, objevené asteroidy s rozměry, pozice tiskárny, verze hry a modu."""
    return call("game_status")


@mcp.tool()
def check_placement(
    building_id: str, x: int, y: int, orientation: Orientation = "Neutral"
) -> dict[str, Any]:
    """Ověří podle pravidel hry, jestli jde budovu postavit na daném místě aktivního asteroidu.

    Nic nestaví. Nehodnotí zásoby materiálu ani to, jestli je místo vhodné (teplo, tlak).

    Args:
        building_id: ID budovy ve hře, např. "Tile", "Ladder", "ManualGenerator".
        x: Sloupec kotevního políčka (spodní řada budovy, u sudé šířky levé ze dvou prostředních).
        y: Řádek kotevního políčka.
        orientation: Otočení budovy.
    """
    return call("check_placement", building_id=building_id, x=x, y=y, orientation=orientation)


@mcp.tool()
def colony_overview() -> dict[str, Any]:
    """Přehled aktivního asteroidu: jídlo, dosažitelné suroviny (kg), počty budov, diagnostika hry a upozornění.

    Když inventory_ready není true, hra zásoby po načtení teprve počítá: jídlu a surovinám nevěř a zeptej se znovu.
    fast_workers = dupliňáci se vyspí okamžitě, výchozí režim má proto jen 1 hodinu spánku a je to v pořádku.
    Suroviny nezahrnují kapaliny a plyny v místnostech a trubkách. Diagnostika je seřazená od nejhorší.
    """
    return call("colony_overview")


@mcp.tool()
def list_duplicants() -> dict[str, Any]:
    """Všichni dupliňáci: stres, jídlo, morálka, vlastnosti, zájmy, dovednosti, volné body a priority prací.

    morale pod morale_needed zvyšuje stres. next_skills = co se může naučit dál; dovednost v oboru zájmu
    (interest) dá morálku navíc, stress_warning = morálka by nestačila. jobs.priority: 0 zakázáno, 3 běžná,
    5 nejvyšší; refuses = práci kvůli vlastnosti nikdy nedělá.
    """
    return call("list_duplicants")


@mcp.tool()
def list_schedules() -> dict[str, Any]:
    """Denní režimy po hodinách (0-23) a kdo je má přiřazené."""
    return call("list_schedules")


@mcp.tool()
def research_status() -> dict[str, Any]:
    """Běžící výzkum, fronta, hotové technologie a co jde začít zkoumat (cena, co odemkne)."""
    return call("research_status")


@mcp.tool()
def learn_skill(duplicant: str, skill_id: str) -> dict[str, Any]:
    """MĚNÍ KOLONII, nejde běžně vrátit: utratí bod dupliňáka za dovednost. Jen po souhlasu hráče.

    Args:
        duplicant: Jméno z list_duplicants.
        skill_id: ID z next_skills, např. "Mining1".
    """
    return call("learn_skill", duplicant=duplicant, skill_id=skill_id)


@mcp.tool()
def set_job_priority(duplicant: str, job_id: str, priority: int) -> dict[str, Any]:
    """MĚNÍ KOLONII: osobní priorita práce dupliňáka, 0 zakázat, 3 běžná, 5 nejvyšší. Jen po souhlasu hráče.

    Args:
        duplicant: Jméno z list_duplicants.
        job_id: ID z jobs, např. "Dig".
        priority: 0 až 5.
    """
    return call("set_job_priority", duplicant=duplicant, job_id=job_id, priority=priority)


@mcp.tool()
def set_research(tech_id: str) -> dict[str, Any]:
    """MĚNÍ KOLONII: začne zkoumat technologii (i chybějící předchozí) a nahradí frontu. Jen po souhlasu hráče."""
    return call("set_research", tech_id=tech_id)


@mcp.tool()
def set_schedule(name: str, hours: list[str], duplicants: list[str] | None = None) -> dict[str, Any]:
    """MĚNÍ KOLONII: upraví denní režim daného jména nebo založí nový. Jen po souhlasu hráče.

    Args:
        name: Jméno režimu; existující se přepíše.
        hours: Přesně 24 ID pro hodiny 0-23: "Worktime", "Hygene", "Recreation", "Sleep".
        duplicants: Kdo se má do režimu přesunout. Bez něj se přiřazení nemění.
    """
    return call("set_schedule", name=name, hours=hours, duplicants=duplicants or [])


class PlanItem(BaseModel):
    """Jedna věc k postavení, vykopání nebo označení."""

    action: Literal["build", "dig", "mark"] = "build"
    x: int = Field(description="Kotevní políčko budovy (viz check_placement), u plochy levý dolní roh.")
    y: int
    building_id: str | None = Field(None, description="ID budovy, jen pro build.")
    orientation: Orientation = "Neutral"
    to_x: int | None = Field(None, description="Konec rovné řady budov 1×1 (trubky, dráty, dlaždice, žebříky).")
    to_y: int | None = None
    width: int | None = Field(None, description="Rozměr plochy pro dig a mark.")
    height: int | None = None
    note: str | None = Field(None, description="Krátká poznámka pro hráče, např. materiál.")


class PlanStep(BaseModel):
    """Krok, který hráč postaví najednou."""

    title: str
    text: str | None = Field(None, description="Co a proč udělat, jedna až dvě věty.")
    items: list[PlanItem]


@mcp.tool()
def show_plan(title: str, steps: list[PlanStep]) -> dict[str, Any]:
    """Nakreslí ve hře plán stavby po krocích (blueprint) a najede kamerou na první krok.

    Nic nestaví. Nahradí předchozí plán, nejvýš 200 míst. Ukládá se pro každou kolonii. Hra průběžně sleduje, co už stojí.
    Stavy: ready = jde postavit teď, blocked = zatím ne (reason), ordered = zadáno, done = hotovo.
    conflict = místo zabírá cizí stavba nebo se kříží porty: hráč ji zbourá, nebo plán změň.
    Blocked je v pořádku, když věc závisí na dřívějším kroku (např. chybí podlaha, která se teprve postaví).
    Překryv položek plánu mezi sebou se nekontroluje.
    """
    return call("show_plan", title=title, steps=[s.model_dump(exclude_none=True) for s in steps])


@mcp.tool()
def plan_status() -> dict[str, Any]:
    """Postup plánu ve hře: na kterém kroku hráč je a co je hotové, zadané nebo blokované."""
    return call("plan_status")


@mcp.tool()
def clear_plan() -> dict[str, Any]:
    """Odstraní plán z obrazovky hry."""
    return call("clear_plan")


@mcp.tool()
def focus_camera(x: int, y: int) -> dict[str, Any]:
    """Přesune pohled hráče na políčko aktivního asteroidu."""
    return call("focus_camera", x=x, y=y)


def main() -> None:
    """Spustí server na stdio."""
    mcp.run()
