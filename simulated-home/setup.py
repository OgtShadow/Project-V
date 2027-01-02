"""Runs inside the container: accounts, rooms and the label "V" after the first start. Repeating it changes nothing.

setup.py          prepares the home and prints the sign-in data for the page
setup.py reset    returns all devices to their initial state
"""
import asyncio
import json
import os
import secrets
import sys

import aiohttp

URL = "http://127.0.0.1:8123"
CLIENT = URL + "/"
# In the volume, outside the repository. The token is for V, an account without administrator rights.
ACCESS = "/config/access.json"

ROOMS = {"living_room": "Salon", "kitchen": "Kuchnia", "bedroom": "Sypialnia", "bathroom": "Łazienka", "hallway": "Przedpokój"}
DEVICES = ("light", "switch", "cover", "climate", "lock", "sensor", "binary_sensor")


class Socket:
    """The WebSocket API of Home Assistant, signed in with a token."""

    def __init__(self, session, token):
        self.session, self.token, self.number = session, token, 0

    async def __aenter__(self):
        self.ws = await self.session.ws_connect(URL + "/api/websocket", max_msg_size=0)
        await self.ws.receive_json()
        await self.ws.send_json({"type": "auth", "access_token": self.token})
        answer = await self.ws.receive_json()
        if answer["type"] != "auth_ok":
            raise SystemExit(f"Home Assistant rejected the token: {answer}")
        return self

    async def __aexit__(self, *_):
        await self.ws.close()

    async def call(self, kind, **data):
        self.number += 1
        await self.ws.send_json({"id": self.number, "type": kind, **data})
        while True:
            answer = await self.ws.receive_json()
            if answer.get("id") == self.number and answer["type"] == "result":
                if not answer["success"]:
                    raise RuntimeError(f"{kind}: {answer['error']}")
                return answer["result"]


async def post(session, path, token=None, form=None, **data):
    headers = {"Authorization": f"Bearer {token}"} if token else {}
    body = {"data": form} if form else {"json": data}
    async with session.post(URL + path, headers=headers, **body) as answer:
        if answer.status >= 400:
            raise RuntimeError(f"{path}: {answer.status} {await answer.text()}")
        return await answer.json()


async def wait(session, seconds=180):
    """Waits until the page answers and all integrations are loaded."""
    for _ in range(seconds):
        try:
            async with session.get(URL + "/api/onboarding") as answer:
                if answer.status == 200:
                    return await answer.json()
                # After the setup this page disappears.
                if answer.status in (401, 404):
                    return []
        except aiohttp.ClientError:
            pass
        await asyncio.sleep(1)
    raise SystemExit("Home Assistant did not start in time. See: docker compose logs homeassistant")


async def wait_for_devices(ws, seconds=60):
    for _ in range(seconds):
        states = {s["entity_id"]: s["state"] for s in await ws.call("get_states")}
        running = (await ws.call("get_config"))["state"] == "RUNNING"
        if running and "lock.hallway_door" in states and "script.reset_simulated_home" in states:
            return states
        await asyncio.sleep(1)
    raise SystemExit("The devices did not appear. See: docker compose logs homeassistant")


async def sign_in(session, username, password):
    flow = await post(session, "/auth/login_flow", client_id=CLIENT, redirect_uri=CLIENT, handler=["homeassistant", None])
    done = await post(session, f"/auth/login_flow/{flow['flow_id']}", client_id=CLIENT, username=username, password=password)
    return await exchange(session, done["result"])


async def exchange(session, code):
    answer = await post(session, "/auth/token", form={"grant_type": "authorization_code", "code": code, "client_id": CLIENT})
    return answer["access_token"]


async def long_token(session, token, name):
    async with Socket(session, token) as ws:
        return await ws.call("auth/long_lived_access_token", client_name=name, lifespan=3650)


async def create_accounts(session, steps):
    access = {"username": "dom", "password": secrets.token_urlsafe(9)}
    code = await post(session, "/api/onboarding/users", client_id=CLIENT, name="Dom", language="pl",
                      username=access["username"], password=access["password"])
    owner = await exchange(session, code["auth_code"])
    for step in ("core_config", "analytics"):
        if step in steps:
            await post(session, f"/api/onboarding/{step}", token=owner)
    if "integration" in steps:
        await post(session, "/api/onboarding/integration", token=owner, client_id=CLIENT, redirect_uri=CLIENT)
    access["admin_token"] = await long_token(session, owner, "setup.py")

    password = secrets.token_urlsafe(24)
    async with Socket(session, owner) as ws:
        user = (await ws.call("config/auth/create", name="V", group_ids=["system-users"]))["user"]
        await ws.call("config/auth_provider/homeassistant/create", user_id=user["id"], username="v", password=password)
    access["v_token"] = await long_token(session, await sign_in(session, "v", password), "Project V")

    with open(os.open(ACCESS, os.O_WRONLY | os.O_CREAT | os.O_TRUNC, 0o600), "w") as file:
        json.dump(access, file)
    return access


async def arrange(ws):
    """Puts the devices into rooms and marks them with the label that lets V see them."""
    areas = {a["name"]: a["area_id"] for a in await ws.call("config/area_registry/list")}
    for name in ROOMS.values():
        if name not in areas:
            areas[name] = (await ws.call("config/area_registry/create", name=name))["area_id"]
    label = next((x["label_id"] for x in await ws.call("config/label_registry/list") if x["name"] == "V"), None)
    if label is None:
        label = (await ws.call("config/label_registry/create", name="V", icon="mdi:robot-happy"))["label_id"]

    count = 0
    for entity in await ws.call("config/entity_registry/list"):
        kind, name = entity["entity_id"].split(".")
        room = next((r for r in ROOMS if name.startswith(r + "_")), None)
        if entity["platform"] != "template" or kind not in DEVICES or room is None:
            continue
        count += 1
        wanted = areas[ROOMS[room]]
        if entity["area_id"] != wanted or label not in entity["labels"]:
            await ws.call("config/entity_registry/update", entity_id=entity["entity_id"], area_id=wanted,
                          labels=sorted({*entity["labels"], label}))
    return count


async def reset(ws):
    await ws.call("call_service", domain="script", service="reset_simulated_home")


async def main():
    async with aiohttp.ClientSession() as session:
        steps = {s["step"] for s in await wait(session) if not s["done"]}
        new = "user" in steps
        if new:
            access = await create_accounts(session, steps)
        elif os.path.exists(ACCESS):
            with open(ACCESS) as file:
                access = json.load(file)
        else:
            raise SystemExit("The accounts exist, but access.json is missing. Build the home again: scripts/home.ps1 -New")

        async with Socket(session, access["admin_token"]) as ws:
            await wait_for_devices(ws)
            if sys.argv[1:] == ["reset"]:
                await reset(ws)
                print("All devices are back in the initial state.")
                return
            count = await arrange(ws)
            if new:
                await reset(ws)
        print(f"The simulated home works, {count} entities in {len(ROOMS)} rooms.")
        print(f"  Page:     {URL}/simulated-home")
        print(f"  User:     {access['username']}")
        print(f"  Password: {access['password']}")


if __name__ == "__main__":
    asyncio.run(main())
