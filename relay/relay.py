"""Pair one invited viewer with one host and forward opaque TLS records."""

import argparse
import asyncio
import logging
import ssl
from dataclasses import dataclass

READY = b"\x01"
MATCHED = b"\x02"
MISSING = b"\x03"
BUSY = b"\x04"
EXPIRED = b"\x05"
LOG = logging.getLogger("rabbitdesk-relay")


@dataclass
class Peer:
    reader: asyncio.StreamReader
    writer: asyncio.StreamWriter
    done: asyncio.Future


class Relay:
    def __init__(self, max_connections=64, room_timeout=300):
        self.max_connections = max_connections
        self.room_timeout = room_timeout
        self.active = 0
        self.rooms = {}

    async def accept(self, reader, writer):
        if self.active >= self.max_connections:
            await self.close(writer)
            return
        self.active += 1
        peer = Peer(reader, writer, asyncio.get_running_loop().create_future())
        try:
            header = await asyncio.wait_for(reader.readexactly(37), 5)
            if header[:4] != b"RDR1":
                return
            token = header[5:]
            if header[4:5] == b"H":
                await self.serve_host(peer, token)
            elif header[4:5] == b"V":
                await self.serve_viewer(peer, token)
        except (OSError, TimeoutError, asyncio.IncompleteReadError):
            pass
        finally:
            try:
                await self.close(writer)
            finally:
                self.active -= 1

    async def serve_host(self, host, token):
        if token in self.rooms or len(self.rooms) >= max(1, self.max_connections // 2):
            await self.reply(host, BUSY)
            return
        self.rooms[token] = host
        disconnected = asyncio.create_task(host.reader.read(1))
        try:
            await self.reply(host, READY)
            done, _ = await asyncio.wait(
                (host.done, disconnected),
                timeout=self.room_timeout,
                return_when=asyncio.FIRST_COMPLETED,
            )
            if not done:
                await self.reply(host, EXPIRED)
            if host.done in done:
                await self.tunnel(host, host.done.result(), disconnected)
        finally:
            if self.rooms.get(token) is host:
                del self.rooms[token]
            if host.done.done() and not host.done.cancelled():
                paired = host.done.result()
                if not paired.done.done():
                    paired.done.set_result(None)
            disconnected.cancel()
            await asyncio.gather(disconnected, return_exceptions=True)

    async def serve_viewer(self, viewer, token):
        host = self.rooms.pop(token, None)
        if host is None or host.writer.is_closing():
            await self.reply(viewer, MISSING)
            return
        host.done.set_result(viewer)
        await viewer.done

    async def tunnel(self, host, viewer, waiting_reader):
        pumps = []
        try:
            if waiting_reader.done():
                return
            waiting_reader.cancel()
            await asyncio.gather(waiting_reader, return_exceptions=True)
            await self.reply(host, MATCHED)
            await self.reply(viewer, MATCHED)
            pumps = [
                asyncio.create_task(self.pump(host.reader, viewer.writer)),
                asyncio.create_task(self.pump(viewer.reader, host.writer)),
            ]
            await asyncio.wait(pumps, return_when=asyncio.FIRST_COMPLETED)
        finally:
            for pump in pumps:
                pump.cancel()
            await asyncio.gather(*pumps, return_exceptions=True)
            if not viewer.done.done():
                viewer.done.set_result(None)

    @staticmethod
    async def reply(peer, response):
        peer.writer.write(response)
        await asyncio.wait_for(peer.writer.drain(), 5)

    @staticmethod
    async def pump(source, destination):
        while data := await asyncio.wait_for(source.read(65536), 35):
            destination.write(data)
            await asyncio.wait_for(destination.drain(), 10)

    @staticmethod
    async def close(writer):
        writer.close()
        try:
            await writer.wait_closed()
        except (OSError, TimeoutError):
            pass


async def run(args):
    context = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
    context.minimum_version = ssl.TLSVersion.TLSv1_2
    context.load_cert_chain(args.cert, args.key)
    relay = Relay(max_connections=args.connections)
    server = await asyncio.start_server(
        relay.accept,
        args.bind,
        args.port,
        ssl=context,
        ssl_handshake_timeout=5,
        ssl_shutdown_timeout=3,
        limit=65536,
        backlog=32,
    )
    LOG.info("Relay listening on %s:%d", *server.sockets[0].getsockname()[:2])
    async with server:
        await server.serve_forever()


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--bind", default="127.0.0.1")
    parser.add_argument("--port", type=int, default=4433)
    parser.add_argument("--cert", required=True)
    parser.add_argument("--key", required=True)
    parser.add_argument("--connections", type=int, default=64, choices=range(2, 513), metavar="2..512")
    logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(message)s")
    try:
        asyncio.run(run(parser.parse_args()))
    except KeyboardInterrupt:
        pass
