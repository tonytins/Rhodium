/// A picture of a window or the screen, without transparency.
public struct Picture: Equatable, Sendable {
    public let width: Int
    public let height: Int

    /// Red, green, and blue for each pixel, a row after another.
    public let pixels: [UInt8]

    init(width: Int, height: Int, pixels: [UInt8]) {
        precondition(pixels.count == width * height * 3)
        (self.width, self.height, self.pixels) = (width, height, pixels)
    }

    /// Reads one in [QOI](https://qoiformat.org), which is how Rhodium sends them.
    public init(qoi file: [UInt8]) throws {
        func number(at place: Int) -> Int { file[place..<place + 4].reduce(0) { $0 << 8 | Int($1) } }
        guard file.count >= 14, file.starts(with: Array("qoif".utf8)) else { throw Self.unreadable }
        let (width, height) = (number(at: 4), number(at: 8))
        guard (1...16_384).contains(width), (1...16_384).contains(height), width * height <= 64 * 1024 * 1024 else { throw Self.unreadable }

        let size = width * height * 3
        var pixels: [UInt8] = []
        pixels.reserveCapacity(size)
        var seen = [(UInt8, UInt8, UInt8, UInt8)](repeating: (0, 0, 0, 0), count: 64)
        var (red, green, blue, alpha): (UInt8, UInt8, UInt8, UInt8) = (0, 0, 0, 255)
        var at = 14
        func take() throws -> UInt8 {
            guard at < file.count else { throw Self.unreadable }
            defer { at += 1 }
            return file[at]
        }

        while pixels.count < size {
            let code = try take()
            var run = 1
            switch code {
            case 0xfe: (red, green, blue) = (try take(), try take(), try take())
            case 0xff: (red, green, blue, alpha) = (try take(), try take(), try take(), try take())
            case 0..<0x40: (red, green, blue, alpha) = seen[Int(code)]
            case 0x40..<0x80:
                red = red &+ (code >> 4 & 3) &- 2
                green = green &+ (code >> 2 & 3) &- 2
                blue = blue &+ (code & 3) &- 2
            case 0x80..<0xc0:
                let step = (code & 63) &- 32
                let others = try take()
                red = red &+ step &+ (others >> 4) &- 8
                green = green &+ step
                blue = blue &+ step &+ (others & 15) &- 8
            default: run = Int(code & 63) + 1
            }
            seen[(Int(red) * 3 + Int(green) * 5 + Int(blue) * 7 + Int(alpha) * 11) % 64] = (red, green, blue, alpha)
            guard pixels.count + run * 3 <= size else { throw Self.unreadable }
            for _ in 0..<run {
                pixels.append(red)
                pixels.append(green)
                pixels.append(blue)
            }
        }
        self.init(width: width, height: height, pixels: pixels)
    }

    private static let unreadable = VdbError.unexpected("a picture that can't be read")

    /// The picture as a PNG file.
    public func png() -> [UInt8] {
        let row = width * 3
        var filtered: [UInt8] = []
        filtered.reserveCapacity((row + 1) * height)
        for y in 0..<height {
            let line = pixels[y * row..<(y + 1) * row]
            // Kept as it is, a row like an earlier one costs almost nothing. As the difference from the one above, a gradient does.
            var above: [UInt8] = []
            if y > 0 {
                above.reserveCapacity(row)
                for x in line.indices { above.append(pixels[x] &- pixels[x - row]) }
            }
            if y > 0, Self.changes(in: above[...]) < Self.changes(in: line) {
                filtered.append(2)
                filtered += above
            } else {
                filtered.append(0)
                filtered += line
            }
        }

        var file: [UInt8] = [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]
        func chunk(_ name: String, _ body: [UInt8]) {
            let named = Array(name.utf8) + body
            file += Deflate.bigEndian(UInt32(body.count)) + named + Deflate.bigEndian(Deflate.crc32(named))
        }
        // Eight bits of red, green, and blue.
        chunk("IHDR", Deflate.bigEndian(UInt32(width)) + Deflate.bigEndian(UInt32(height)) + [8, 2, 0, 0, 0])
        chunk("IDAT", Deflate.zlib(filtered))
        chunk("IEND", [])
        return file
    }

    // How often a row differs from the pixel before, which is what makes it take room.
    private static func changes(in line: ArraySlice<UInt8>) -> Int {
        var count = 0
        for index in line.indices.dropFirst(3) where line[index] != line[index - 3] { count += 1 }
        return count
    }
}
