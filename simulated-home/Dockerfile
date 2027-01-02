# The real Home Assistant with an invented flat. docs/symulowany-dom.md describes the devices.
# 2026.12.2 fixed a serious security hole, so never go below it.
FROM homeassistant/home-assistant:2026.12.4

COPY config/ /simulated-home/config/
COPY setup.py check.py /simulated-home/
# Runs before Home Assistant at every start, so an update of the files reaches the volume.
COPY copy-config.sh /etc/cont-init.d/simulated-home.sh
RUN chmod +x /etc/cont-init.d/simulated-home.sh
