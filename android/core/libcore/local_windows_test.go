package libcore

import (
	"encoding/json"
	"strings"
	"testing"

	"github.com/metacubex/mihomo/hub/executor"
)

func TestWindowsModes(t *testing.T) {
	p, err := parseImport(panelLink)
	if err != nil {
		t.Fatal(err)
	}
	o := Options{Profile: p[0], Routing: DefaultRouting(), MixedPort: 7890}
	o.Routing.Mode = "global"
	for _, mode := range []string{"local", "off", "proxy", "bypass"} {
		t.Run(mode, func(t *testing.T) {
			opt := o
			if mode != "local" {
				opt.Desktop = &Desktop{PerAppMode: mode, Apps: []string{`C:\Program Files (x86)\Test,Inc\工具.exe`}}
			}
			data, err := PreviewWindows(opt)
			if err != nil {
				t.Fatal(err)
			}
			var cfg map[string]any
			if err = json.Unmarshal(data, &cfg); err != nil {
				t.Fatal(err)
			}
			if cfg["bind-address"] != "127.0.0.1" || cfg["allow-lan"] != false || cfg["mixed-port"] != float64(7890) {
				t.Fatal("not loopback only")
			}
			tun, ok := cfg["tun"].(map[string]any)
			if mode == "local" {
				if ok {
					t.Fatal("unexpected tun")
				}
			} else if !ok || tun["auto-route"] != true || tun["file-descriptor"] != nil {
				t.Fatal("invalid desktop tun")
			}
			if mode == "proxy" || mode == "bypass" {
				if !strings.Contains(string(data), "PROCESS-PATH-REGEX") {
					t.Fatal("missing app matcher")
				}
			}
			if _, err = executor.ParseWithBytes(data); err != nil {
				t.Fatal(err)
			}
		})
	}
	o.MixedPort = 0
	if _, err = PreviewWindows(o); err == nil {
		t.Fatal("accepted missing local port")
	}
}
