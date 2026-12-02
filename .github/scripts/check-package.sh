#!/usr/bin/env bash
# Installs the packed library into a new application, takes the steps of docs/guides/setting-up-a-host.md, and checks
# that the application serves a page with FlButton, the stylesheet and the script.
#
#   check-package.sh <folder with the .nupkg> <version>
set -euo pipefail

feed=$1
version=$2
port=5611
address="http://127.0.0.1:$port"

work=$(mktemp -d)
server=
cleanup() {
  if [ -n "$server" ]; then kill "$server" 2> /dev/null || true; fi
  rm -rf "$work" || true
}
trap cleanup EXIT

fail() {
  echo "check-package: $1" >&2
  exit 1
}

# The feed is a copy inside the work folder, named by a relative path, and the packages folder is its own: the
# application then gets this file, not a package of the same version that the machine has seen before.
mkdir "$work/feed"
cp "$feed/FluentCMS.Components.$version.nupkg" "$work/feed/"
export NUGET_PACKAGES="$work/packages"
cd "$work"
cat > nuget.config << 'EOF'
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="packed" value="feed" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
</configuration>
EOF

dotnet new blazor --empty --name Host --output Host > /dev/null
cd Host
dotnet add package FluentCMS.Components --version "$version"

stylesheet='<link rel="stylesheet" href="@Assets["_content/FluentCMS.Components/fluentcms-components.css"]" />'
sed -i "s|^\( *\)<link rel=\"stylesheet\" href=\"@Assets\[\"app.css\"\]\" />|\1$stylesheet\n&|" Components/App.razor
sed -i 's|<body>|<body class="fl-root">|' Components/App.razor
sed -i 's|^var app = builder.Build();|builder.Services.AddFluentCmsComponents();\n\n&|' Program.cs
echo '@using FluentCMS.Components' >> Components/_Imports.razor
cat > Components/Pages/Home.razor << 'EOF'
@page "/"

<PageTitle>Projects</PageTitle>

<h1>Projects</h1>
<FlButton Variant="FlButtonVariant.Primary" Icon="FlIcons.Plus" Href="projects/new">New project</FlButton>
EOF

grep -q 'fluentcms-components.css' Components/App.razor || fail "the template's App.razor has no app.css link to put the stylesheet before."
grep -q 'class="fl-root"' Components/App.razor || fail "the template's App.razor has no plain <body>."
grep -q 'AddFluentCmsComponents' Program.cs || fail "the template's Program.cs has no 'var app = builder.Build();'."

# Published, as a host is deployed: a build serves the files of a package from the packages folder in Development only.
dotnet publish --nologo -v quiet -c Release -o "$work/site"

cd "$work/site"
dotnet Host.dll --urls "$address" > "$work/server.log" 2>&1 &
server=$!
for _ in $(seq 1 60); do
  if curl --silent --fail --output "$work/home.html" "$address/"; then break; fi
  kill -0 "$server" 2> /dev/null || { cat "$work/server.log" >&2; fail "the application stopped before it answered."; }
  sleep 1
done
[ -s "$work/home.html" ] || { cat "$work/server.log" >&2; fail "the application did not answer at $address."; }

grep -q '<a [^>]*class="fl-button[ "]' "$work/home.html" || fail "the page has no FlButton link."
grep -q '<body class="fl-root">' "$work/home.html" || fail "the page has no fl-root body."

# The address of the stylesheet carries the fingerprint the framework gave it, so it is read from the page.
href=$(grep -o '_content/FluentCMS.Components/fluentcms-components[^"]*\.css' "$work/home.html" | head -n 1)
[ -n "$href" ] || fail "the page does not link the stylesheet."
curl --silent --fail --output "$work/library.css" "$address/$href" || fail "$href is not served."
grep -q '@layer fl.base, fl.tokens, fl.components;' "$work/library.css" || fail "$href is not the library's stylesheet."

# Blazor loads the initializers that this list names.
curl --silent --fail --output "$work/modules.json" "$address/Host.modules.json" || fail "Host.modules.json is not served."
script=$(grep -o '_content/FluentCMS.Components/[^"]*\.lib\.module\.js' "$work/modules.json" | head -n 1)
[ -n "$script" ] || fail "Host.modules.json does not name the library's script."
curl --silent --fail --output /dev/null "$address/$script" || fail "$script is not served."

# The package carries the component reference, where docs/components/README.md says an agent finds it.
reference="$NUGET_PACKAGES/fluentcms.components/$version/docs/components/README.md"
[ -s "$reference" ] || fail "the package has no docs/components/README.md."
[ -s "$NUGET_PACKAGES/fluentcms.components/$version/docs/components/button.md" ] || fail "the package has no docs/components/button.md."

echo "check-package: FluentCMS.Components $version installs into a new application, which serves FlButton, $href and $script."
