#!/usr/bin/with-contenv sh
mkdir -p /config/packages
rm -f /config/packages/*.yaml
cp -r /simulated-home/config/. /config/
