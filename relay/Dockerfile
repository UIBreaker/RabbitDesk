FROM python:3.13.18-slim-bookworm@sha256:1284ed9f6807edb3fb05db99bce501971395b964ea445bc6d19d4eb5712ffeb6
WORKDIR /app
COPY relay.py .
USER 10001:10001
ENTRYPOINT ["python", "-B", "-u", "relay.py"]
