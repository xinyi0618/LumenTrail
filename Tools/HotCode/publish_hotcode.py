#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""把两份由 HybridCLR 编译好的 LumenTrail.HotCode.dll 打成客户端可校验/下载的代码热更包。
基础 exe 不需要重新编译；重新发布某个 .dll 只需改这里的一个版本目录并重新运行本脚本。"""
from pathlib import Path
import base64, hashlib, json, datetime, sys
ROOT=Path(__file__).resolve().parent
UPDATES=ROOT.parent/"HotUpdateServer"/"Updates"
OUT=UPDATES/"code"
META=[
 ("rule-1.0.1", {"codeVersion":"rule-1.0.1","title":"规则 1.0.1 · 第一关光屑 12→8","publishedAt":"2026-12-26",
  "summary":"规则代码热更（A）：第一关通关需求从 12 降到 8；HUD 与通关判定一致改变，其余关卡保持内置。",
  "notes":["真实 C# 方法 RequiredDust(levelIndex,builtinGoal) 经 HybridCLR 解释执行；不是资源/文案替换","base AOT rule 12 → hot assembly A rule 8"]}),
 ("rule-1.0.2", {"codeVersion":"rule-1.0.2","title":"规则 1.0.2 · 第一关光屑 12→5","publishedAt":"2026-12-26",
  "summary":"规则代码热更（B，最新）：同一原 exe 可再换成第一关只需 5 个光屑；验证代码规则可迭代发布。",
  "notes":["与 A 同一程序集名/同一入口方法，仅方法体与规则返回值不同（DLL SHA-256 不同）","base AOT rule 12 → hot assembly B rule 5"]}),
]
def sha(b): return hashlib.sha256(b).hexdigest()
if OUT.exists():
 import shutil; shutil.rmtree(OUT)
OUT.mkdir(parents=True)
packages=[]
for folder,meta in META:
 dll=(ROOT/"releases"/folder/"LumenTrail.HotCode.dll").read_bytes()
 dllsha=sha(dll)
 pack={"schema":1,"codeVersion":meta["codeVersion"],"title":meta["title"],"entryType":"LumenTrail.HotCode.HotRules",
       "summary":meta["summary"],"files":[{"file":"LumenTrail.HotCode.dll","sha256":dllsha,"base64":base64.b64encode(dll).decode("ascii")}],
       "notes":meta["notes"]}
 pb=json.dumps(pack,ensure_ascii=False,separators=(",",":")).encode("utf-8")
 fname=meta["codeVersion"]+".hotcode.json"; (OUT/fname).write_bytes(pb)
 e={"codeVersion":meta["codeVersion"],"title":meta["title"],"publishedAt":meta["publishedAt"],"size":len(pb),"sha256":sha(pb),"url":fname,"entryType":pack["entryType"],"summary":meta["summary"],"notes":meta["notes"]}
 packages.append(e); print(meta["codeVersion"],"dll",len(dll),dllsha[:16],"pack",len(pb),sha(pb)[:16],"payload sha",dllsha)
cat={"schema":1,"channel":"stable","generatedAt":"2026-12-26T21:00:00+08:00","latest":"rule-1.0.2","packages":packages}
(OUT/"catalog.json").write_text(json.dumps(cat,ensure_ascii=False,indent=2),encoding="utf-8")
print("catalog",(OUT/"catalog.json").stat().st_size,"latest",cat["latest"])

