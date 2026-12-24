package libcore

// WindowsOptions keeps local and TUN previews on the same path as startup.
func WindowsOptions(o Options) Options {
	o.Router = nil
	o.LocalOnly = o.Desktop == nil
	if o.LocalOnly {
		o.Routing.FakeIP = false
	}
	return o
}

func StartWindows(o Options) error { return start(WindowsOptions(o)) }

func PreviewWindows(o Options) ([]byte, error) {
	return buildConfig(WindowsOptions(o))
}
