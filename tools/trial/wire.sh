#!/usr/bin/env bash
# Runs the agent for the harness and writes down everything the two say to each other, the pictures included.
#   wire.sh <folder> <command> [arguments]
folder="$1"; shift
tee "$folder/to-agent.jsonl" | "$@" | tee "$folder/from-agent.jsonl"
