using System.Buffers.Binary;
using IslandEditor.Core.Games;

namespace IslandEditor.Viewer;

/// <summary>
/// Runs small Anno 1800 functions straight from Anno1800.exe over a memory image, so a value the engine computes
/// (a settings default, a quality row, an XOR-stored constant) comes from the engine's own instructions instead of a
/// typed table. It interprets a subset of x86-64: the integer moves, ALU, shifts, branches, push/pop, call/ret and the
/// SSE register moves these functions use. Loads outside the image read the exe (RIP-relative constants) or the
/// scratch memory earlier stores wrote (stack, globals). Any instruction outside the subset stops the run with
/// <see cref="StopException"/>; the caller reports it NOT FOUND. Nothing is approximated.
/// </summary>
internal sealed class ExeX64Runner
{
	/// <summary>The run hit something it does not interpret; <see cref="Ip"/> names the instruction.</summary>
	internal sealed class StopException(ulong ip, string what) : Exception($"0x{ip:x}: {what}")
	{
		public ulong Ip { get; } = ip;
	}

	public const int Rax = 0, Rcx = 1, Rdx = 2, Rbx = 3, Rsp = 4, Rbp = 5, Rsi = 6, Rdi = 7;

	/// <summary>A return address no function owns: reaching it ends the run.</summary>
	private const ulong Sentinel = 0x0000_7fff_dead_0000;

	private const ulong StackTop = 0x0000_0200_0001_0000;

	private readonly GameExecutable _exe;
	private readonly Dictionary<ulong, byte> _scratch = [];
	private readonly Stack<Frame> _frames = new();
	private bool _zf, _cf, _sf, _of;
	private ulong _ip, _rcxWrittenAt, _previousIp;

	private sealed record Frame(ulong Target, ulong ReturnIp, ulong RspAfterPush, byte[] Image, ulong[] Registers);

	public ExeX64Runner(GameExecutable exe, int imageSize)
	{
		_exe = exe;
		Image = new byte[imageSize];
	}

	/// <summary>The object image the run writes; its base address is <see cref="ImageBase"/>.</summary>
	public byte[] Image { get; }

	/// <summary>An address outside the exe range, so image pointers never alias exe data.</summary>
	public ulong ImageBase { get; } = 0x0000_0100_0000_0000;

	public ulong[] R { get; } = new ulong[16];

	/// <summary>Calls the run did not enter, and followed calls that stopped and were rolled back.</summary>
	public List<string> Notes { get; } = [];

	/// <summary>
	/// Runs the function at <paramref name="entry"/> until it returns. A call is followed when
	/// <paramref name="follow"/> says so: the callee runs on a snapshot and is rolled back (and noted) if it stops.
	/// Otherwise the call is skipped, noted, and <c>rax</c> reads 0.
	/// </summary>
	public void Run(ulong entry, Func<ulong, ExeX64Runner, bool> follow, int maxSteps = 50000)
	{
		R[Rsp] = StackTop;
		Push(Sentinel);
		_frames.Clear();
		_ip = entry;
		for (int step = 0; step < maxSteps; step++)
		{
			if (_ip == Sentinel)
			{
				return;
			}
			ulong current = _ip;
			try
			{
				Step(follow);
				_previousIp = current;
			}
			catch (StopException exception) when (_frames.Count > 0)
			{
				Frame frame = _frames.Pop();
				Array.Copy(frame.Image, Image, Image.Length);
				Array.Copy(frame.Registers, R, R.Length);
				R[Rsp] = frame.RspAfterPush + 8;
				R[Rax] = 0;
				Notes.Add($"call 0x{frame.Target:x} rolled back: {exception.Message}");
				_ip = frame.ReturnIp;
			}
		}
		throw new StopException(_ip, $"no return within {maxSteps} instructions");
	}

	/// <summary>True when the instruction just before the current one wrote <c>rcx</c> (a <c>this</c> set up for the call).</summary>
	public bool RcxSetForThisCall => _rcxWrittenAt == _previousIp;

	// ---- memory -------------------------------------------------------------------------------------------

	private bool InImage(ulong address, int size) => address >= ImageBase && address + (ulong)size <= ImageBase + (ulong)Image.Length;

	private static bool InExe(ulong address) => address is >= 0x140000000 and < 0x160000000;

	public ulong Load(ulong address, int size)
	{
		ulong value = 0;
		if (InImage(address, size))
		{
			for (int i = 0; i < size; i++)
			{
				value |= (ulong)Image[(int)(address - ImageBase) + i] << (8 * i);
			}
			return value;
		}
		bool written = false;
		for (int i = 0; i < size && !written; i++)
		{
			written = _scratch.ContainsKey(address + (ulong)i);
		}
		if (!written && InExe(address))
		{
			byte[] raw = _exe.Read(address, size, out string reason) ?? throw new StopException(_ip, $"exe read at 0x{address:x} failed: {reason}");
			for (int i = 0; i < size; i++)
			{
				value |= (ulong)raw[i] << (8 * i);
			}
			return value;
		}
		for (int i = 0; i < size; i++)
		{
			value |= (ulong)(_scratch.TryGetValue(address + (ulong)i, out byte b) ? b : (byte)0) << (8 * i);
		}
		return value;
	}

	public void Store(ulong address, ulong value, int size)
	{
		if (InImage(address, size))
		{
			for (int i = 0; i < size; i++)
			{
				Image[(int)(address - ImageBase) + i] = (byte)(value >> (8 * i));
			}
			return;
		}
		for (int i = 0; i < size; i++)
		{
			_scratch[address + (ulong)i] = (byte)(value >> (8 * i));
		}
	}

	private void Push(ulong value)
	{
		R[Rsp] -= 8;
		Store(R[Rsp], value, 8);
	}

	private ulong Pop()
	{
		ulong value = Load(R[Rsp], 8);
		R[Rsp] += 8;
		return value;
	}

	// ---- registers ----------------------------------------------------------------------------------------

	private static ulong Mask(int size) => size == 8 ? ulong.MaxValue : (1UL << (8 * size)) - 1;

	private ulong GetReg(int reg, int size, bool rex) =>
		size == 1 && !rex && reg is >= 4 and <= 7 ? (R[reg - 4] >> 8) & 0xff : R[reg] & Mask(size);

	private void SetReg(int reg, int size, bool rex, ulong value)
	{
		if (size == 1 && !rex && reg is >= 4 and <= 7)
		{
			R[reg - 4] = (R[reg - 4] & ~0xff00UL) | ((value & 0xff) << 8);
			return;
		}
		R[reg] = size switch
		{
			8 => value,
			4 => value & 0xffffffff,
			2 => (R[reg] & ~0xffffUL) | (value & 0xffff),
			_ => (R[reg] & ~0xffUL) | (value & 0xff),
		};
		if (reg == Rcx)
		{
			_rcxWrittenAt = _ip;
		}
	}

	// ---- decoding -----------------------------------------------------------------------------------------

	private struct Operand
	{
		public bool IsReg;
		public int Reg;
		public ulong Address;
		public bool Rip;
	}

	private Operand ModRm(byte[] code, ref int p, int rex, out int regField)
	{
		byte modrm = code[p++];
		int mod = modrm >> 6, rm = modrm & 7;
		regField = ((modrm >> 3) & 7) | ((rex & 4) << 1);
		if (mod == 3)
		{
			return new Operand { IsReg = true, Reg = rm | ((rex & 1) << 3) };
		}
		ulong address = 0;
		bool rip = false;
		if (rm == 4)
		{
			byte sib = code[p++];
			int scale = 1 << (sib >> 6), index = ((sib >> 3) & 7) | ((rex & 2) << 2), b = sib & 7;
			if (index != 4)
			{
				address += R[index] * (ulong)scale;
			}
			if (b == 5 && mod == 0)
			{
				address += (ulong)(long)BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(p));
				p += 4;
			}
			else
			{
				address += R[b | ((rex & 1) << 3)];
			}
		}
		else if (rm == 5 && mod == 0)
		{
			rip = true;
			address = (ulong)(long)BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(p));
			p += 4;
		}
		else
		{
			address += R[rm | ((rex & 1) << 3)];
		}
		if (mod == 1)
		{
			address += (ulong)(long)(sbyte)code[p++];
		}
		else if (mod == 2)
		{
			address += (ulong)(long)BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(p));
			p += 4;
		}
		return new Operand { Address = address, Rip = rip };
	}

	private static ulong Resolve(Operand operand, ulong next) => operand.Rip ? next + operand.Address : operand.Address;

	private ulong ReadOperand(Operand operand, ulong next, int size, bool rex) =>
		operand.IsReg ? GetReg(operand.Reg, size, rex) : Load(Resolve(operand, next), size);

	private void WriteOperand(Operand operand, ulong next, int size, bool rex, ulong value)
	{
		if (operand.IsReg)
		{
			SetReg(operand.Reg, size, rex, value);
		}
		else
		{
			Store(Resolve(operand, next), value, size);
		}
	}

	// ---- ALU ----------------------------------------------------------------------------------------------

	/// <summary>kind: 0 add, 1 or, 4 and, 5 sub, 6 xor, 7 cmp (sub, no store). Returns the result; sets ZF/CF/SF/OF.</summary>
	private ulong Alu(int kind, ulong a, ulong b, int size)
	{
		ulong mask = Mask(size), top = 1UL << ((8 * size) - 1);
		a &= mask;
		b &= mask;
		ulong r;
		switch (kind)
		{
			case 0:
				r = (a + b) & mask;
				_cf = r < a;
				_of = ((a ^ r) & (b ^ r) & top) != 0;
				break;
			case 5:
			case 7:
				r = (a - b) & mask;
				_cf = a < b;
				_of = ((a ^ b) & (a ^ r) & top) != 0;
				break;
			case 1: r = a | b; _cf = _of = false; break;
			case 4: r = a & b; _cf = _of = false; break;
			case 6: r = a ^ b; _cf = _of = false; break;
			default: throw new StopException(_ip, $"ALU kind {kind} (adc/sbb) not interpreted");
		}
		_zf = r == 0;
		_sf = (r & top) != 0;
		return r;
	}

	private bool Condition(int cc) => cc switch
	{
		0x0 => _of,
		0x1 => !_of,
		0x2 => _cf,
		0x3 => !_cf,
		0x4 => _zf,
		0x5 => !_zf,
		0x6 => _cf || _zf,
		0x7 => !_cf && !_zf,
		0x8 => _sf,
		0x9 => !_sf,
		0xC => _sf != _of,
		0xD => _sf == _of,
		0xE => _zf || _sf != _of,
		0xF => !_zf && _sf == _of,
		_ => throw new StopException(_ip, $"condition code {cc:x} (parity) not interpreted"),
	};

	// ---- one instruction ----------------------------------------------------------------------------------

	private void Step(Func<ulong, ExeX64Runner, bool> follow)
	{
		byte[] code = _exe.Read(_ip, 16, out string reason) ?? throw new StopException(_ip, $"code unreadable: {reason}");
		int p = 0;
		bool op16 = false;
		byte repeat = 0;
		while (code[p] is 0x66 or 0xF2 or 0xF3)
		{
			if (code[p] == 0x66)
			{
				op16 = true;
			}
			else
			{
				repeat = code[p];
			}
			p++;
		}
		int rex = (code[p] & 0xF0) == 0x40 ? code[p++] : 0;
		bool hasRex = rex != 0, w = (rex & 8) != 0;
		int size = w ? 8 : op16 ? 2 : 4;
		byte op = code[p++];
		ulong ImmSigned(int bytes)
		{
			ulong v = bytes switch
			{
				1 => (ulong)(long)(sbyte)code[p],
				2 => (ulong)(long)BinaryPrimitives.ReadInt16LittleEndian(code.AsSpan(p)),
				_ => (ulong)(long)BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(p)),
			};
			p += bytes;
			return v;
		}
		int ImmBytes(int operandSize) => operandSize == 1 ? 1 : operandSize == 2 ? 2 : 4;
		ulong Next() => _ip + (ulong)p;
		Operand m;
		int reg;

		// ALU r/m forms 00-3D (add/or/and/sub/xor/cmp; adc/sbb stop in Alu).
		if (op < 0x40 && (op & 7) <= 5 && op != 0x0F)
		{
			int kind = op >> 3, form = op & 7;
			int s = (form & 1) == 0 ? 1 : size;
			if (form <= 3)
			{
				m = ModRm(code, ref p, rex, out reg);
				ulong next = Next();
				ulong a = form <= 1 ? ReadOperand(m, next, s, hasRex) : GetReg(reg, s, hasRex);
				ulong b = form <= 1 ? GetReg(reg, s, hasRex) : ReadOperand(m, next, s, hasRex);
				ulong r = Alu(kind, a, b, s);
				if (kind != 7)
				{
					if (form <= 1)
					{
						WriteOperand(m, next, s, hasRex, r);
					}
					else
					{
						SetReg(reg, s, hasRex, r);
					}
				}
			}
			else
			{
				ulong imm = ImmSigned(ImmBytes(s));
				ulong r = Alu(kind, GetReg(Rax, s, hasRex), imm, s);
				if (kind != 7)
				{
					SetReg(Rax, s, hasRex, r);
				}
			}
			_ip = Next();
			return;
		}
		switch (op)
		{
			case >= 0x50 and <= 0x57:
				Push(R[(op - 0x50) | ((rex & 1) << 3)]);
				_ip = Next();
				return;
			case >= 0x58 and <= 0x5F:
				R[(op - 0x58) | ((rex & 1) << 3)] = Pop();
				_ip = Next();
				return;
			case 0x63:
			{
				m = ModRm(code, ref p, rex, out reg);
				ulong v = (ulong)(long)(int)ReadOperand(m, Next(), 4, hasRex);
				SetReg(reg, size, hasRex, v);
				_ip = Next();
				return;
			}
			case >= 0x70 and <= 0x7F:
			{
				ulong rel = ImmSigned(1);
				_ip = Condition(op - 0x70) ? Next() + rel : Next();
				return;
			}
			case 0x80 or 0x81 or 0x83:
			{
				int s = op == 0x80 ? 1 : size;
				m = ModRm(code, ref p, rex, out reg);
				ulong imm = ImmSigned(op == 0x81 ? ImmBytes(s) : 1);
				ulong next = Next();
				ulong r = Alu(reg & 7, ReadOperand(m, next, s, hasRex), imm, s);
				if ((reg & 7) != 7)
				{
					WriteOperand(m, next, s, hasRex, r);
				}
				_ip = next;
				return;
			}
			case 0x84 or 0x85:
			{
				int s = op == 0x84 ? 1 : size;
				m = ModRm(code, ref p, rex, out reg);
				Alu(4, ReadOperand(m, Next(), s, hasRex), GetReg(reg, s, hasRex), s);
				_ip = Next();
				return;
			}
			case 0x88 or 0x89:
			{
				int s = op == 0x88 ? 1 : size;
				m = ModRm(code, ref p, rex, out reg);
				WriteOperand(m, Next(), s, hasRex, GetReg(reg, s, hasRex));
				_ip = Next();
				return;
			}
			case 0x8A or 0x8B:
			{
				int s = op == 0x8A ? 1 : size;
				m = ModRm(code, ref p, rex, out reg);
				SetReg(reg, s, hasRex, ReadOperand(m, Next(), s, hasRex));
				_ip = Next();
				return;
			}
			case 0x8D:
				m = ModRm(code, ref p, rex, out reg);
				if (m.IsReg)
				{
					throw new StopException(_ip, "lea with a register operand");
				}
				SetReg(reg, size, hasRex, Resolve(m, Next()));
				_ip = Next();
				return;
			case 0x90:
				_ip = Next();
				return;
			case 0xA8 or 0xA9:
			{
				int s = op == 0xA8 ? 1 : size;
				Alu(4, GetReg(Rax, s, hasRex), ImmSigned(ImmBytes(s)), s);
				_ip = Next();
				return;
			}
			case >= 0xB0 and <= 0xB7:
				SetReg((op - 0xB0) | ((rex & 1) << 3), 1, hasRex, code[p++]);
				_ip = Next();
				return;
			case >= 0xB8 and <= 0xBF:
			{
				int target = (op - 0xB8) | ((rex & 1) << 3);
				ulong v;
				if (w)
				{
					v = BinaryPrimitives.ReadUInt64LittleEndian(code.AsSpan(p));
					p += 8;
				}
				else
				{
					v = ImmSigned(ImmBytes(size)) & Mask(size);
				}
				SetReg(target, size, hasRex, v);
				_ip = Next();
				return;
			}
			case 0xC1 or 0xD1:
			{
				m = ModRm(code, ref p, rex, out reg);
				int count = (op == 0xC1 ? code[p++] : 1) & (size == 8 ? 63 : 31);
				ulong next = Next();
				ulong v = ReadOperand(m, next, size, hasRex);
				int bits = 8 * size;
				ulong r = (reg & 7) switch
				{
					4 => v << count,
					5 => v >> count,
					7 => (ulong)(((long)(v << (64 - bits))) >> (64 - bits + count)),
					_ => throw new StopException(_ip, $"shift /{reg & 7} not interpreted"),
				};
				r &= Mask(size);
				_zf = r == 0;
				_sf = (r & (1UL << (bits - 1))) != 0;
				WriteOperand(m, next, size, hasRex, r);
				_ip = next;
				return;
			}
			case 0xC3:
			{
				ulong target = Pop();
				if (_frames.Count > 0 && _frames.Peek().ReturnIp == target)
				{
					_frames.Pop();
				}
				_ip = target;
				return;
			}
			case 0xC6 or 0xC7:
			{
				int s = op == 0xC6 ? 1 : size;
				m = ModRm(code, ref p, rex, out reg);
				ulong imm = ImmSigned(ImmBytes(s));
				WriteOperand(m, Next(), s, hasRex, imm & Mask(s));
				_ip = Next();
				return;
			}
			case 0xE8:
			{
				ulong rel = ImmSigned(4);
				ulong next = Next(), target = next + rel;
				if (follow(target, this))
				{
					Push(next);
					_frames.Push(new Frame(target, next, R[Rsp], (byte[])Image.Clone(), (ulong[])R.Clone()));
					_ip = target;
				}
				else
				{
					Notes.Add($"call 0x{target:x} at 0x{_ip:x} not entered");
					R[Rax] = 0;
					_ip = next;
				}
				return;
			}
			case 0xE9:
			{
				ulong rel = ImmSigned(4);
				_ip = Next() + rel;
				return;
			}
			case 0xEB:
			{
				ulong rel = ImmSigned(1);
				_ip = Next() + rel;
				return;
			}
			case 0xF7:
			{
				m = ModRm(code, ref p, rex, out reg);
				switch (reg & 7)
				{
					case 0:
					{
						ulong imm = ImmSigned(ImmBytes(size));
						Alu(4, ReadOperand(m, Next(), size, hasRex), imm, size);
						break;
					}
					case 5 when size == 8:
					{
						Int128 product = (Int128)(long)R[Rax] * (long)ReadOperand(m, Next(), 8, hasRex);
						R[Rax] = (ulong)(long)product;
						R[Rdx] = (ulong)(long)(product >> 64);
						break;
					}
					default:
						throw new StopException(_ip, $"F7 /{reg & 7} not interpreted");
				}
				_ip = Next();
				return;
			}
			case 0x69 or 0x6B:
			{
				m = ModRm(code, ref p, rex, out reg);
				ulong imm = ImmSigned(op == 0x6B ? 1 : ImmBytes(size));
				ulong v = (ulong)((long)ReadOperand(m, Next(), size, hasRex) * (long)imm);
				SetReg(reg, size, hasRex, v & Mask(size));
				_ip = Next();
				return;
			}
			case 0xFF:
			{
				m = ModRm(code, ref p, rex, out reg);
				ulong next = Next();
				if ((reg & 7) is 0 or 1)
				{
					bool carry = _cf;
					ulong r = Alu((reg & 7) == 0 ? 0 : 5, ReadOperand(m, next, size, hasRex), 1, size);
					_cf = carry; // inc/dec leave CF alone
					WriteOperand(m, next, size, hasRex, r);
					_ip = next;
					return;
				}
				throw new StopException(_ip, $"FF /{reg & 7} not interpreted");
			}
			case 0x0F:
				TwoByte(code, ref p, rex, hasRex, size, repeat, op16, follow);
				return;
			default:
				throw new StopException(_ip, $"opcode {op:x2} not interpreted");
		}
	}

	private void TwoByte(byte[] code, ref int p, int rex, bool hasRex, int size, byte repeat, bool op16, Func<ulong, ExeX64Runner, bool> follow)
	{
		byte op = code[p++];
		int reg;
		Operand m;
		switch (op)
		{
			// SSE register moves (movups/movaps/movss/movsd/movdqa/movdqu/movq/xorps/pxor): the values only feed the
			// functions' own change detection on the stack, so loads are not modelled; a store into the image stops.
			case 0x10 or 0x11 or 0x28 or 0x29 or 0x6F or 0x7F or 0xD6 or 0x57 or 0xEF:
			{
				m = ModRm(code, ref p, rex, out reg);
				bool store = op is 0x11 or 0x29 or 0x7F or 0xD6;
				if (store && !m.IsReg)
				{
					ulong address = Resolve(m, _ip + (ulong)p);
					if (InImage(address, 1))
					{
						throw new StopException(_ip, "SSE store into the object image is not modelled");
					}
				}
				_ip += (ulong)p;
				return;
			}
			case 0x1F:
				ModRm(code, ref p, rex, out _);
				_ip += (ulong)p;
				return;
			case >= 0x40 and <= 0x4F:
			{
				m = ModRm(code, ref p, rex, out reg);
				ulong v = ReadOperand(m, _ip + (ulong)p, size, hasRex);
				if (Condition(op - 0x40))
				{
					SetReg(reg, size, hasRex, v);
				}
				else if (size == 4)
				{
					SetReg(reg, 4, hasRex, GetReg(reg, 4, hasRex)); // a 32-bit cmov zero-extends even when it does not move
				}
				_ip += (ulong)p;
				return;
			}
			case >= 0x80 and <= 0x8F:
			{
				ulong rel = (ulong)(long)BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(p));
				p += 4;
				ulong next = _ip + (ulong)p;
				_ip = Condition(op - 0x80) ? next + rel : next;
				return;
			}
			case 0x94 or 0x95:
				m = ModRm(code, ref p, rex, out _);
				WriteOperand(m, _ip + (ulong)p, 1, hasRex, (op == 0x94 ? _zf : !_zf) ? 1UL : 0UL);
				_ip += (ulong)p;
				return;
			case 0xB6 or 0xB7 or 0xBE or 0xBF:
			{
				int source = op is 0xB6 or 0xBE ? 1 : 2;
				m = ModRm(code, ref p, rex, out reg);
				ulong v = ReadOperand(m, _ip + (ulong)p, source, hasRex);
				if (op is 0xBE or 0xBF)
				{
					v = source == 1 ? (ulong)(long)(sbyte)v : (ulong)(long)(short)v;
				}
				SetReg(reg, size, hasRex, v & Mask(size));
				_ip += (ulong)p;
				return;
			}
			case 0xAF:
			{
				m = ModRm(code, ref p, rex, out reg);
				ulong v = (ulong)((long)GetReg(reg, size, hasRex) * (long)ReadOperand(m, _ip + (ulong)p, size, hasRex));
				SetReg(reg, size, hasRex, v & Mask(size));
				_ip += (ulong)p;
				return;
			}
			default:
				throw new StopException(_ip, $"opcode 0f {op:x2} not interpreted");
		}
	}
}
