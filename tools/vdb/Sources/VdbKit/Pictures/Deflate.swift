/// Just enough of zlib's format to write a PNG: repeats are found, and written with the codes the format fixes. Foundation has no
/// compression outside Apple's platforms, and a window is mostly repeats, so the rest of the format would save little.
///
/// The formats are RFC 1950 and RFC 1951.
enum Deflate {
    private static let window = 32 * 1024
    private static let shortest = 3
    private static let longest = 258
    private static let hashSize = 1 << 15

    // How many earlier places are tried for a longer repeat.
    private static let tries = 24

    /// Compresses to a zlib stream.
    static func zlib(_ data: [UInt8]) -> [UInt8] {
        var bits = BitWriter(bytes: [0x78, 0x01])
        bits.write(1, count: 1)
        bits.write(1, count: 2)

        // The last place each three bytes were seen, and the one before each place.
        var last = [Int32](repeating: -1, count: hashSize)
        var before = [Int32](repeating: -1, count: window)
        data.withUnsafeBufferPointer { data in
            func hash(_ at: Int) -> Int {
                let three = UInt32(data[at]) | UInt32(data[at + 1]) << 8 | UInt32(data[at + 2]) << 16
                return Int((three &* 0x9E37_79B1) >> 17)
            }
            func remember(_ at: Int) {
                guard at + shortest <= data.count else { return }
                let key = hash(at)
                before[at % window] = last[key]
                last[key] = Int32(at)
            }

            var at = 0
            while at < data.count {
                var (length, distance) = (0, 0)
                if at + shortest <= data.count {
                    let most = min(longest, data.count - at)
                    var place = Int(last[hash(at)])
                    for _ in 0..<tries {
                        guard place >= 0, at - place <= window else { break }
                        var same = 0
                        while same < most, data[place + same] == data[at + same] { same += 1 }
                        if same > length { (length, distance) = (same, at - place) }
                        if length == most { break }
                        let earlier = Int(before[place % window])
                        // A place that's been written over leads somewhere newer.
                        guard earlier < place else { break }
                        place = earlier
                    }
                }

                if length >= shortest {
                    bits.writeRepeat(length: length, distance: distance)
                    for step in 0..<length { remember(at + step) }
                    at += length
                } else {
                    bits.writeSymbol(Int(data[at]))
                    remember(at)
                    at += 1
                }
            }
        }
        bits.writeSymbol(256)
        return bits.finished() + bigEndian(adler32(data))
    }

    static func bigEndian(_ number: UInt32) -> [UInt8] {
        [24, 16, 8, 0].map { UInt8(truncatingIfNeeded: number >> $0) }
    }

    static func adler32(_ data: [UInt8]) -> UInt32 {
        var (low, high): (UInt32, UInt32) = (1, 0)
        for byte in data {
            low = (low + UInt32(byte)) % 65_521
            high = (high + low) % 65_521
        }
        return high << 16 | low
    }

    static func crc32(_ data: [UInt8]) -> UInt32 {
        var crc: UInt32 = 0xffff_ffff
        for byte in data { crc = crcTable[Int((crc ^ UInt32(byte)) & 0xff)] ^ crc >> 8 }
        return ~crc
    }

    private static let crcTable: [UInt32] = (0..<256).map { start in
        (0..<8).reduce(UInt32(start)) { crc, _ in crc & 1 == 1 ? 0xedb8_8320 ^ crc >> 1 : crc >> 1 }
    }

    /// Bits, the lowest of each byte first.
    private struct BitWriter {
        private static let lengthStarts = [3, 4, 5, 6, 7, 8, 9, 10, 11, 13, 15, 17, 19, 23, 27, 31, 35, 43, 51, 59, 67, 83, 99, 115, 131, 163, 195, 227, 258]
        private static let distanceStarts = [
            1, 2, 3, 4, 5, 7, 9, 13, 17, 25, 33, 49, 65, 97, 129, 193, 257, 385, 513, 769, 1025, 1537, 2049, 3073, 4097, 6145, 8193, 12_289,
            16_385, 24_577,
        ]

        private var bytes: [UInt8]
        private var waiting: UInt64 = 0
        private var count = 0

        init(bytes: [UInt8]) { self.bytes = bytes }

        mutating func write(_ value: Int, count more: Int) {
            waiting |= UInt64(value) << UInt64(count)
            count += more
            while count >= 8 {
                bytes.append(UInt8(truncatingIfNeeded: waiting))
                waiting >>= 8
                count -= 8
            }
        }

        /// A byte, the end, or a length, in the codes that are fixed.
        mutating func writeSymbol(_ symbol: Int) {
            switch symbol {
            case 0..<144: writeCode(0x30 + symbol, count: 8)
            case 144..<256: writeCode(0x190 + symbol - 144, count: 9)
            case 256..<280: writeCode(symbol - 256, count: 7)
            default: writeCode(0xc0 + symbol - 280, count: 8)
            }
        }

        mutating func writeRepeat(length: Int, distance: Int) {
            // The longest has a code of its own. The rest have as many more bits as reach the next start.
            let long = Self.lengthStarts.lastIndex { $0 <= length }!
            writeSymbol(257 + long)
            write(length - Self.lengthStarts[long], count: long < 8 || long == 28 ? 0 : long / 4 - 1)
            let far = Self.distanceStarts.lastIndex { $0 <= distance }!
            writeCode(far, count: 5)
            write(distance - Self.distanceStarts[far], count: far < 4 ? 0 : far / 2 - 1)
        }

        func finished() -> [UInt8] {
            count > 0 ? bytes + [UInt8(truncatingIfNeeded: waiting)] : bytes
        }

        // Codes go in from their highest bit, unlike everything else.
        private mutating func writeCode(_ code: Int, count: Int) {
            var turned = 0
            for bit in 0..<count where code >> bit & 1 == 1 { turned |= 1 << (count - 1 - bit) }
            write(turned, count: count)
        }
    }
}
