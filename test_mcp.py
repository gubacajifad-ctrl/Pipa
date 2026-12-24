"""Run with mcp 1.30.0 and PipaTeste.exe. No external network is needed."""
from mcp.server.fastmcp import FastMCP
from pathlib import Path
import subprocess, socket, threading, time, uvicorn

def test(use_json):
    calls=[]
    with socket.socket() as sock:
        sock.bind(("127.0.0.1",0))
        port=sock.getsockname()[1]
        app=FastMCP("Pipa real integration",host="127.0.0.1",port=port,json_response=use_json)
        @app.tool()
        def somar(a:int,b:int)->int:
            """Soma dois números inteiros."""
            calls.append((a,b))
            return a+b
        server=uvicorn.Server(uvicorn.Config(app.streamable_http_app(),log_level="error",access_log=False))
        thread=threading.Thread(target=server.run,kwargs=dict(sockets=[sock]),daemon=True)
        thread.start()
        try:
            for i in range(100):
                if server.started:break
                time.sleep(.05)
            assert server.started
            exe=Path(__file__).resolve().parents[1]/"Pipa-Desktop"/"PipaTeste.exe"
            subprocess.run([str(exe),"--mcp-real",f"http://127.0.0.1:{port}/mcp"],check=True,timeout=45,creationflags=subprocess.CREATE_NO_WINDOW)
            assert calls==[(17,25)],calls
            print("JSON" if use_json else "SSE",calls,flush=True)
        finally:
            server.should_exit=True
            thread.join(5)

if __name__=="__main__":
    test(True)
    test(False)
