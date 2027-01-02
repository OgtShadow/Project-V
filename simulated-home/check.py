"""Checks the simulated home the way V will use it: with the token of an account without administrator rights.

Runs inside the container in about a minute, and leaves all devices in the initial state.
"""
import asyncio
import json
import sys

import aiohttp

from setup import ACCESS, ROOMS, Socket, URL, reset

failed = []


def check(name, good, seen=""):
    print(("ok    " if good else "WRONG ") + name + ("" if good else f"  {seen}"))
    if not good:
        failed.append(name)


class Home:
    def __init__(self, session, token):
        self.session, self.headers = session, {"Authorization": f"Bearer {token}"}

    async def state(self, entity):
        async with self.session.get(f"{URL}/api/states/{entity}", headers=self.headers) as answer:
            return await answer.json()

    async def act(self, service, entity, **data):
        async with self.session.post(f"{URL}/api/services/{service.replace('.', '/')}", headers=self.headers,
                                     json={"entity_id": entity, **data}) as answer:
            return answer.status

    async def until(self, entity, wanted, seconds=5):
        """Returns the last state, as soon as it is the wanted one."""
        for _ in range(seconds * 10):
            state = await self.state(entity)
            if wanted(state):
                break
            await asyncio.sleep(0.1)
        return state

    async def expect(self, name, entity, wanted, seconds=5):
        state = await self.until(entity, wanted, seconds)
        check(name, wanted(state), {"state": state.get("state"), **state.get("attributes", {})})


def near(value, wanted, by):
    return value is not None and abs(value - wanted) <= by


async def main():
    with open(ACCESS) as file:
        access = json.load(file)
    async with aiohttp.ClientSession() as session:
        home = Home(session, access["v_token"])
        async with Socket(session, access["admin_token"]) as admin:
            await reset(admin)
            try:
                await look(session, home, access["v_token"])
                await asyncio.gather(lights(home), switches(home), blind(home, "living_room"), blind_stops(home),
                                     heating(home), lock(home), sensors(home), failures(home))
            finally:
                # Without the failures first, or the lamp would not listen.
                await reset(admin)
    print(f"{len(failed)} wrong" if failed else "Everything works.")
    sys.exit(1 if failed else 0)


async def look(session, home, token):
    async with Socket(session, token) as ws:
        user = await ws.call("auth/current_user")
        check("V is not an administrator", not user["is_admin"] and not user["is_owner"], user)
        labels = {x["name"]: x["label_id"] for x in await ws.call("config/label_registry/list")}
        areas = {a["area_id"]: a["name"] for a in await ws.call("config/area_registry/list")}
        entities = (await ws.call("config/entity_registry/list_for_display"))["entities"]
        mine = {e["ei"]: areas.get(e.get("ai")) for e in entities if labels.get("V") in e.get("lb", [])}
        check("V sees 23 entities with its label", len(mine) == 23, mine)
        wrong = {e: a for e, a in mine.items() if not any(e.split(".")[1].startswith(r + "_") and a == n for r, n in ROOMS.items())}
        check("every entity is in its room", not wrong, wrong)
    bad = [e for e in mine if (await home.state(e)).get("state") in (None, "unknown", "unavailable")]
    check("every entity has a state", not bad, bad)


async def lights(home):
    for name in ("living_room_main", "kitchen_main", "bedroom_main", "bathroom_main", "hallway_main"):
        entity = "light." + name
        await home.act("light.turn_on", entity)
        await home.expect(f"{entity} turns on", entity, lambda s: s["state"] == "on")
        await home.act("light.turn_off", entity)
        await home.expect(f"{entity} turns off", entity, lambda s: s["state"] == "off")

    main = "light.living_room_main"
    await home.act("light.turn_on", main, brightness_pct=50)
    await home.expect("brightness 50%", main, lambda s: near(s["attributes"].get("brightness"), 128, 2))

    strip = "light.living_room_strip"
    await home.act("light.turn_on", strip, hs_color=[280, 90], brightness_pct=40)
    await home.expect("violet at 40% in one command", strip, lambda s: s["state"] == "on"
                      and near(s["attributes"]["brightness"], 102, 2) and near(s["attributes"]["hs_color"][0], 280, 1))

    desk = "light.living_room_desk"
    await home.act("light.turn_on", desk, color_temp_kelvin=6000, brightness_pct=80)
    await home.expect("cold white at 80% in one command", desk, lambda s: s["state"] == "on"
                      and near(s["attributes"]["brightness"], 204, 2) and near(s["attributes"]["color_temp_kelvin"], 6000, 50))


async def switches(home):
    for entity in ("switch.living_room_tv", "switch.kitchen_coffee"):
        for service, state in (("turn_on", "on"), ("turn_off", "off")):
            await home.act("switch." + service, entity)
            await home.expect(f"{entity} {state}", entity, lambda s: s["state"] == state)


async def blind(home, room):
    entity = f"cover.{room}_blind"
    start = asyncio.get_running_loop().time()
    await home.act("cover.close_cover", entity)
    await home.expect("the blind says that it is closing", entity, lambda s: s["state"] == "closing", 2)
    await home.expect("the blind closes", entity, lambda s: s["state"] == "closed", 25)
    took = asyncio.get_running_loop().time() - start
    check("it takes about 15 seconds", 10 <= took <= 22, round(took, 1))


async def blind_stops(home):
    entity = "cover.bedroom_blind"
    await home.act("cover.set_cover_position", entity, position=30)
    await asyncio.sleep(4)
    await home.act("cover.stop_cover", entity)
    await asyncio.sleep(1.5)
    first = (await home.state(entity))["attributes"]["current_position"]
    await asyncio.sleep(2.5)
    state = await home.state(entity)
    check("the blind stops half way", 30 < first < 100 and state["state"] == "open"
          and state["attributes"]["current_position"] == first, state)
    await home.act("cover.set_cover_position", entity, position=90)
    await home.expect("the blind goes to a position", entity,
                      lambda s: s["attributes"]["current_position"] == 90 and s["state"] == "open", 15)


async def heating(home):
    for room in ("living_room", "bedroom"):
        entity = f"climate.{room}_heating"
        before = (await home.state(entity))["attributes"]["current_temperature"]
        await home.act("climate.set_temperature", entity, temperature=23.5)
        await home.expect(f"{entity} takes 23.5", entity, lambda s: s["attributes"]["temperature"] == 23.5)
        now = (await home.state(entity))["attributes"]["current_temperature"]
        check(f"{entity} does not warm the room at once", now <= before + 0.2, now)


async def lock(home):
    entity = "lock.hallway_door"
    for service, state in (("unlock", "unlocked"), ("lock", "locked")):
        await home.act("lock." + service, entity)
        await home.expect(f"the door is {state}", entity, lambda s: s["state"] == state)


async def sensors(home):
    for helper, entity in (("kitchen_water", "kitchen_water"), ("bedroom_window_open", "bedroom_window"), ("hallway_door_open", "hallway_door")):
        await home.act("input_boolean.turn_on", "input_boolean." + helper)
        await home.expect(f"binary_sensor.{entity} notices", "binary_sensor." + entity, lambda s: s["state"] == "on")
    await home.act("input_number.set_value", "input_number.bathroom_humidity", value=80)
    await home.expect("humidity in the bathroom", "sensor.bathroom_humidity", lambda s: s["state"].startswith("80"))


async def failures(home):
    entity = "light.bedroom_bedside"
    await home.act("input_boolean.turn_on", "input_boolean.failure_bedside_stuck")
    status = await home.act("light.turn_on", entity)
    await asyncio.sleep(1)
    state = (await home.state(entity))["state"]
    check("the broken lamp accepts a command and does nothing", status == 200 and state == "off", (status, state))
    await home.act("input_boolean.turn_off", "input_boolean.failure_bedside_stuck")
    await home.act("light.turn_on", entity, brightness_pct=10)
    await home.expect("the repaired lamp works", entity, lambda s: s["state"] == "on")
    await home.act("input_boolean.turn_on", "input_boolean.failure_bedside_offline")
    await home.expect("the lamp does not answer", entity, lambda s: s["state"] == "unavailable")


if __name__ == "__main__":
    asyncio.run(main())
