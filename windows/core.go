//go:build ignore

// Build this file explicitly from android/core, outside the server module.
package main

import (
	"bufio"
	"encoding/base64"
	"encoding/json"
	"errors"
	"fmt"
	"io"
	"os"
	"path/filepath"
	"strconv"
	"strings"
	"time"

	"github.com/bidabrain/mieru_ui/android/core/libcore"
)

func read(in *bufio.Reader) ([]byte, error) {
	line, err := in.ReadString('\n')
	if err != nil {
		return nil, err
	}
	// Console.InputEncoding and PowerShell's pipeline writer can each add a BOM.
	return base64.StdEncoding.DecodeString(strings.TrimLeft(line, "\uFEFF"))
}

func main() {
	if err := run(); err != nil {
		fmt.Println("ERROR", err)
	}
}

func run() error {
	if len(os.Args) != 4 {
		return errors.New("参数错误")
	}
	in := bufio.NewReader(os.Stdin)
	data, err := read(in)
	if err != nil {
		return err
	}
	raw, err := libcore.ParseLinks(string(data))
	var profiles []libcore.Profile
	if err != nil || json.Unmarshal([]byte(raw), &profiles) != nil || len(profiles) == 0 {
		return errors.New("请检查分享链接或客户端 JSON 格式")
	}
	action := os.Args[1]
	if action == "list" {
		for _, p := range profiles {
			b, _ := json.Marshal(p)
			link, err := libcore.ProfileLink(string(b))
			if err != nil {
				return err
			}
			fmt.Println("NODE", base64.StdEncoding.EncodeToString([]byte(p.Name+"  ·  "+p.Server)), base64.StdEncoding.EncodeToString([]byte(link)))
		}
		return nil
	}
	o := libcore.Options{Profile: profiles[0], Routing: libcore.DefaultRouting()}
	if action == "run" || action == "delay" || action == "preview" || action == "geo" {
		opts, err := read(in)
		if err != nil {
			return err
		}
		if action == "delay" {
			b, _ := json.Marshal(profiles[0])
			ms, err := libcore.TestDelay(string(b), string(opts), 5000)
			if err != nil {
				return errors.New("测速失败")
			}
			fmt.Println("DELAY", ms)
			return nil
		}
		if err = json.Unmarshal(opts, &o); err != nil {
			return err
		}
		if action == "preview" {
			b, err := libcore.PreviewWindows(o)
			if err != nil {
				return err
			}
			fmt.Println("CONFIG", base64.StdEncoding.EncodeToString(b))
			return nil
		}
	} else {
		// Simple local launch for command-line diagnostics.
		i, err := strconv.Atoi(action)
		if err != nil || i < 0 || i >= len(profiles) {
			return errors.New("节点无效")
		}
		o.Profile = profiles[i]
		o.Routing.Mode = os.Args[2]
		o.MixedPort, err = strconv.Atoi(os.Args[3])
		if err != nil {
			return err
		}
	}
	dir, err := os.UserCacheDir()
	if err != nil {
		return err
	}
	if err = libcore.Init(filepath.Join(dir, "Mieru", "core")); err != nil {
		return err
	}
	if action == "geo" {
		b, _ := json.Marshal(o)
		if err = libcore.UpdateGeoFor(string(b)); err != nil {
			return err
		}
		fmt.Println("UPDATED")
		return nil
	}
	done := make(chan struct{})
	go func() { _, _ = io.Copy(io.Discard, in); close(done) }()
	if err = libcore.StartWindows(o); err != nil {
		return err
	}
	defer libcore.Stop()
	fmt.Println("READY")
	ticker := time.NewTicker(time.Second)
	defer ticker.Stop()
	var seq int64
	for {
		select {
		case <-done:
			return nil
		case <-ticker.C:
			fmt.Println("STATS", libcore.Traffic())
			logs := libcore.Logs(seq)
			var batch struct{ Next int64 }
			if json.Unmarshal([]byte(logs), &batch) == nil && batch.Next > seq {
				seq = batch.Next
				fmt.Println("LOG", logs)
			}
		}
	}
}
