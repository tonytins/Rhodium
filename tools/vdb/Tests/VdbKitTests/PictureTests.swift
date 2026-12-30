import Foundation
import Testing
@testable import VdbKit

struct PictureTests {
    // One of each kind of code: a colour, the one before again, a small step, a larger one, one that was seen, and one with alpha.
    @Test func everyKindOfPixelIsRead() throws {
        let file: [UInt8] = Array("qoif".utf8) + [0, 0, 0, 4, 0, 0, 0, 2, 3, 0]
            + [0xfe, 10, 20, 30, 0xc1, 0b01_11_10_01, 0x80 | 42, 0x9a, 0x09, 0xff, 1, 2, 3, 128, 0xc0]
            + [0, 0, 0, 0, 0, 0, 0, 1]
        let picture = try Picture(qoi: file)
        #expect((picture.width, picture.height) == (4, 2))
        #expect(picture.pixels == [
            10, 20, 30, 10, 20, 30, 10, 20, 30, 11, 20, 29,
            22, 30, 41, 10, 20, 30, 1, 2, 3, 1, 2, 3,
        ])
        for length in 0..<file.count - 8 {
            #expect(throws: VdbError.self, "\(length) bytes") { try Picture(qoi: Array(file[..<length])) }
        }
    }

    @Test(arguments: [(0, 1), (1, 0), (70_000, 1), (16_384, 16_384)])
    func aSizeThatCannotBeIsRefused(width: Int, height: Int) {
        let size = [width, height].flatMap { side in [24, 16, 8, 0].map { UInt8(truncatingIfNeeded: side >> $0) } }
        #expect(throws: VdbError.self) { try Picture(qoi: Array("qoif".utf8) + size + [3, 0, 0xc0]) }
    }

    @Test func checksumsMatchTheirStandards() {
        #expect(Deflate.crc32(Array("123456789".utf8)) == 0xcbf4_3926)
        #expect(Deflate.adler32(Array("Wikipedia".utf8)) == 0x11e6_0398)
    }

    // Nothing, noise, one long run, repeats far apart, and repeats of every length.
    @Test func whatIsCompressedComesBack() {
        var random = Seeded(state: 7)
        let noise = (0..<40_000).map { _ in UInt8.random(in: 0...255, using: &random) }
        let lengths = (1...300).flatMap { [UInt8](repeating: UInt8($0 % 7), count: $0) + [UInt8($0 % 251)] }
        let flat = [UInt8](repeating: 9, count: 100_000)
        let window = Array(noise[..<32_768])
        let samples: [[UInt8]] = [[], [1], [1, 2, 3], noise, flat, window + window, noise + noise[..<500], lengths]
        for data in samples {
            let packed = Deflate.zlib(data)
            #expect(inflate(packed) == data)
        }
        #expect(Deflate.zlib(flat).count < 1000)
    }

    @Test func aPictureBecomesAPNG() throws {
        // A gradient over flat stripes, so both kinds of row are used.
        let (width, height) = (60, 40)
        var pixels: [UInt8] = []
        for y in 0..<height {
            for x in 0..<width {
                pixels += y < 20 ? [UInt8(x * 4), UInt8(x * 4 + y), UInt8(y)] : [UInt8(x / 10 * 9), 7, 200]
            }
        }
        let file = Picture(width: width, height: height, pixels: pixels).png()
        #expect(file.starts(with: [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]))

        var chunks: [String: [UInt8]] = [:]
        var at = 8
        while at < file.count {
            let length: Int = file[at..<at + 4].reduce(0) { $0 << 8 | Int($1) }
            let named = Array(file[at + 4..<at + 8 + length])
            #expect(Array(file[at + 8 + length..<at + 12 + length]) == Deflate.bigEndian(Deflate.crc32(named)))
            chunks[String(decoding: named[..<4], as: UTF8.self)] = Array(named[4...])
            at += 12 + length
        }
        #expect(chunks["IHDR"] == [0, 0, 0, 60, 0, 0, 0, 40, 8, 2, 0, 0, 0])
        #expect(chunks["IEND"] == [])

        let rows = try #require(inflate(chunks["IDAT"] ?? []))
        var read: [UInt8] = []
        var kinds: Set<UInt8> = []
        for y in 0..<height {
            let size = width * 3 + 1
            let row = rows[y * size..<(y + 1) * size]
            kinds.insert(row.first!)
            for byte in row.dropFirst() { read.append(row.first == 2 ? byte &+ read[read.count - width * 3] : byte) }
        }
        #expect(read == pixels)
        #expect(kinds == [0, 2])
    }

    // Reads the one kind of block that's written, straight from RFC 1951.
    private func inflate(_ stream: [UInt8]) -> [UInt8]? {
        var bit = 16
        func take(_ count: Int) -> Int {
            (0..<count).reduce(0) { value, place in
                defer { bit += 1 }
                return value | Int(stream[bit / 8] >> UInt8(bit % 8) & 1) << place
            }
        }
        func code(_ count: Int, after start: Int = 0) -> Int { (0..<count).reduce(start) { value, _ in value << 1 | take(1) } }
        func symbol() -> Int {
            let seven = code(7)
            if seven < 24 { return 256 + seven }
            let eight = code(1, after: seven)
            if (0x30..<0xc0).contains(eight) { return eight - 0x30 }
            if (0xc0..<0xc8).contains(eight) { return eight - 0xc0 + 280 }
            return code(1, after: eight) - 0x190 + 144
        }

        guard take(1) == 1, take(2) == 1 else { return nil }
        var data: [UInt8] = []
        while true {
            let found = symbol()
            if found == 256 { break }
            if found < 256 {
                data.append(UInt8(found))
                continue
            }
            let long = found - 257
            let extra = long < 8 || long == 28 ? 0 : long / 4 - 1
            var length = long + 3
            if long == 28 { length = 258 } else if long >= 8 { length = 3 + ((4 + long % 4) << extra) + take(extra) }
            let far = code(5)
            let more = far < 4 ? 0 : far / 2 - 1
            let distance = far < 4 ? far + 1 : 1 + ((2 + far % 2) << more) + take(more)
            guard distance <= min(data.count, 32_768) else { return nil }
            for _ in 0..<length { data.append(data[data.count - distance]) }
        }
        return Array(stream[((bit + 7) / 8)...]) == Deflate.bigEndian(Deflate.adler32(data)) ? data : nil
    }

    private struct Seeded: RandomNumberGenerator {
        var state: UInt64
        mutating func next() -> UInt64 {
            state = state &* 6_364_136_223_846_793_005 &+ 1_442_695_040_888_963_407
            return (state ^ state >> 31) &* 0x9E37_79B9_7F4A_7C15
        }
    }
}
