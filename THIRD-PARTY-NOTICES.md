# Third-party notices

The [MIT license](LICENSE) applies to original FuzzyTurtle code unless
otherwise indicated. Third-party components retain their own licenses.

## Interactive Brokers TWS API 10.54.01

Copyright (C) 2013-2026 Interactive Brokers LLC.

The [client](external/InteractiveBrokers/client) and [protocol definitions](external/InteractiveBrokers/proto)
are distributed under the [GNU General Public License, version 3 or later](external/InteractiveBrokers/LICENSE),
without warranty. The original [NOTICE](external/InteractiveBrokers/NOTICE)
covers the full upstream package. Only the C# client and its schemas
are used here. Google.Protobuf uses the [BSD 3-Clause license](external/InteractiveBrokers/THIRD_PARTY_LICENSES/BSD-3-CLAUSE.txt).
The [upstream license files](external/InteractiveBrokers/THIRD_PARTY_LICENSES)
are included for reference.

The history importer and connection library link with this client.
The combined works are distributed under GPL-3.0-or-later.
FuzzyTurtle's independently authored files remain
available separately under MIT. The offline replay program has no IBKR
dependency. If redistributing either combined binary, preserve the notices
and license and provide corresponding source as required by the GPL,
including [build instructions](docs/ibkr.md) and build files.
