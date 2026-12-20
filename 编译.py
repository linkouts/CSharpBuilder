#!/usr/bin/env python3
# -*- coding: utf-8 -*-

import re
import shutil
import subprocess
import sys
from pathlib import Path

# 编译配置：Debug 或 Release
CONFIGURATION = "Release"

# 是否发布成单文件（True = 尽量生成单个 exe）
PUBLISH_SINGLE_FILE = True


def parse_dropped_paths(raw: str):
    """解析拖入终端的路径，支持带引号的路径和多个文件。"""
    raw = raw.strip()
    if not raw:
        return []

    parts = re.findall(r'"([^"]+)"|(\S+)', raw)
    paths = []
    for quoted, bare in parts:
        p = (quoted or bare).strip().strip('"').strip("'")
        if p:
            paths.append(p)
    return paths


def resolve_targets(path_str: str):
    """把拖入的路径解析为 .sln 或 .csproj 文件。"""
    p = Path(path_str).expanduser()

    if not p.exists():
        print(f"[错误] 路径不存在：{p}")
        return []

    if p.is_dir():
        slns = sorted(p.glob("*.sln"))
        if slns:
            print(f"[提示] 使用解决方案：{slns[0].name}")
            return [slns[0]]

        csprojs = sorted(p.glob("*.csproj"))
        if csprojs:
            print(f"[提示] 使用项目文件：{csprojs[0].name}")
            return [csprojs[0]]

        print(f"[错误] 目录中未找到 .sln 或 .csproj：{p}")
        return []

    if p.suffix.lower() in (".sln", ".csproj"):
        return [p]

    print(f"[错误] 不支持的文件：{p.name}。请拖入 .sln 或 .csproj 文件。")
    return []


def build_target(target: Path, configuration: str) -> bool:
    """编译 / 发布一个 .sln 或 .csproj 文件。"""
    dotnet = shutil.which("dotnet")
    if not dotnet:
        print("[错误] 未找到 dotnet 命令。")
        print("请安装 .NET SDK 并确保已加入 PATH。")
        return False

    # 输出目录
    out_dir = target.parent / "publish"

    if PUBLISH_SINGLE_FILE:
        # 发布成单文件
        cmd = [
            "dotnet", "publish",
            str(target),
            "-c", configuration,
            "-r", "win-x64",
            "--self-contained", "false",
            "-p:PublishSingleFile=true",
            "-p:IncludeNativeLibrariesForSelfExtract=true",
            "-p:DebugType=none",
            "-o", str(out_dir)
        ]
        print("\n[执行单文件发布]", subprocess.list2cmdline(cmd))
    else:
        # 普通编译
        cmd = ["dotnet", "build", str(target), "-c", configuration]
        print("\n[执行普通编译]", subprocess.list2cmdline(cmd))

    try:
        result = subprocess.run(cmd)
    except Exception as e:
        print(f"[错误] 启动编译命令失败：{e}")
        return False

    if result.returncode == 0:
        print(f"[成功] {target}")
        if PUBLISH_SINGLE_FILE:
            print(f"[提示] 单文件已输出到：{out_dir}")
            print("      正常情况下里面只有一个 .exe，把它复制走就可以用了。")
        return True

    print(f"[失败] {target}（退出码 {result.returncode}）")
    return False


def compile_paths(raw_paths, configuration):
    targets = []

    for raw in raw_paths:
        targets.extend(resolve_targets(raw))

    if not targets:
        print("[结束] 没有可编译的目标。")
        return

    ok = 0
    fail = 0

    for target in targets:
        if build_target(target, configuration):
            ok += 1
        else:
            fail += 1

    print(f"\n[汇总] 成功 {ok} 个，失败 {fail} 个。")


def main():
    if len(sys.argv) > 1:
        compile_paths(sys.argv[1:], CONFIGURATION)
        return

    print("C# 工程拖拽编译脚本（已支持单文件发布）")
    print("将 .sln 或 .csproj 文件拖到本窗口，然后按回车。")
    print(f"当前模式：{'单文件发布' if PUBLISH_SINGLE_FILE else '普通编译'}")

    while True:
        raw = input("\n拖入文件（输入 q 退出）> ").strip()

        if raw.lower() in ("q", "quit", "exit"):
            break

        if not raw:
            continue

        paths = parse_dropped_paths(raw)

        if not paths:
            print("[错误] 没有识别到路径。")
            continue

        compile_paths(paths, CONFIGURATION)

    if sys.stdin.isatty():
        input("按回车退出...")


if __name__ == "__main__":
    main()