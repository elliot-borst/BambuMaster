#!/bin/sh
# Prints the app's version (X.Y.Z) from VERSION, the only place it's written.
cat "$(dirname "$0")/../../VERSION"
