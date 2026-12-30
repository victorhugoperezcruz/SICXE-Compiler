using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProyectoSoftwareSistemas
{
    public class ElementoTABSE
    {
        public string SeccionControl { get; set; } = "";
        public string Simbolo { get; set; } = "";
        public int Direccion { get; set; }
        public int Longitud { get; set; }
    }

    public class ArchivoObjeto
    {
        public string NombreArchivo { get; set; } = "";
        public List<string> Registros { get; set; } = new();
    }

    public class CeldaMemoria
    {
        public string ValorHex { get; set; } = "FF";
        public bool Existe { get; set; }
        public bool Modificado { get; set; }
    }

    public class FilaMemoria
    {
        public bool EsSeparador { get; set; }
        public string DireccionHex { get; set; } = "";
        public CeldaMemoria[] Celdas { get; set; } = new CeldaMemoria[16];
    }

    public class MotorCargadorLigador
    {
        public int DirProg { get; private set; }
        public int DirSc { get; private set; }
        public int DirEj { get; private set; }
        public bool Paso1Iniciado => ArchivosCargados.Count > 0;
        public bool Paso2Completado { get; private set; }

        public List<ArchivoObjeto> ArchivosCargados { get; } = new();
        public List<ElementoTABSE> TABSE { get; } = new();

        private readonly Dictionary<int, byte> _memoriaFisica = new();
        private readonly HashSet<int> _bytesModificados = new();
        private int _minDirVisual = 0xFFFFFF;
        private int _maxDirVisual = 0;

        public string TamanoProgramaHex => Paso1Iniciado ? (DirSc - DirProg).ToString("X4") + "H" : "";

        public void ConfigurarDirProg(string dirProgHex)
        {
            if (Paso1Iniciado) return;

            if (string.IsNullOrWhiteSpace(dirProgHex) ||
                !int.TryParse(dirProgHex.Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int dir))
            {
                throw new ArgumentException("Ingresa una Dirección de Carga (DIRPROG) válida en hexadecimal (ej. 4000).");
            }

            DirProg = dir;
            DirSc = dir;
            DirEj = dir;
        }

        public void EjecutarPaso1(string nombreArchivo, List<string> registros)
        {
            if (Paso2Completado)
                throw new InvalidOperationException("El Paso 2 ya se ejecutó. Limpia el cargador para iniciar una nueva sesión.");

            int lonSc = 0;
            var tabseTemporal = new List<ElementoTABSE>();

            foreach (string regRaw in registros)
            {
                if (string.IsNullOrWhiteSpace(regRaw)) continue;
                string reg = regRaw.TrimEnd();

                if (reg.StartsWith("H"))
                {
                    if (reg.Length < 13) throw new Exception($"Registro H malformado: {reg}");

                    string longitudStr = reg.Substring(reg.Length - 6, 6);
                    lonSc = Convert.ToInt32(longitudStr, 16);
                    string currentSeccion = reg.Substring(1, reg.Length - 13).Trim();

                    if (TABSE.Any(t => t.SeccionControl == currentSeccion) ||
                        tabseTemporal.Any(t => t.SeccionControl == currentSeccion))
                    {
                        throw new Exception($"Símbolo externo duplicado (Sección): {currentSeccion}");
                    }

                    tabseTemporal.Add(new ElementoTABSE
                    {
                        SeccionControl = currentSeccion,
                        Direccion = DirSc,
                        Longitud = lonSc
                    });
                }
                else if (reg.StartsWith("D"))
                {
                    string datosD = reg.Substring(1);
                    var matches = Regex.Matches(datosD, @"([A-Za-z_][A-Za-z0-9_]*)\s*([0-9A-Fa-f]{6})");

                    if (matches.Count == 0 && datosD.Length > 0)
                    {
                        while (datosD.Length >= 12)
                        {
                            string sim = datosD.Substring(0, 6).Trim();
                            int dirRelativa = Convert.ToInt32(datosD.Substring(6, 6), 16);

                            if (TABSE.Any(t => t.Simbolo == sim) || tabseTemporal.Any(t => t.Simbolo == sim))
                                throw new Exception($"Símbolo externo duplicado: {sim}");

                            tabseTemporal.Add(new ElementoTABSE { Simbolo = sim, Direccion = DirSc + dirRelativa });
                            datosD = datosD.Substring(12);
                        }
                    }
                    else
                    {
                        foreach (Match m in matches)
                        {
                            string sim = m.Groups[1].Value.ToUpperInvariant();
                            int dirRelativa = Convert.ToInt32(m.Groups[2].Value, 16);

                            if (TABSE.Any(t => t.Simbolo == sim) || tabseTemporal.Any(t => t.Simbolo == sim))
                                throw new Exception($"Símbolo externo duplicado: {sim}");

                            tabseTemporal.Add(new ElementoTABSE { Simbolo = sim, Direccion = DirSc + dirRelativa });
                        }
                    }
                }
            }

            TABSE.AddRange(tabseTemporal);
            ArchivosCargados.Add(new ArchivoObjeto
            {
                NombreArchivo = nombreArchivo,
                Registros = registros.ToList()
            });

            DirSc += lonSc;
        }

        public void EjecutarPaso2()
        {
            if (ArchivosCargados.Count == 0)
                throw new InvalidOperationException("Carga al menos un módulo objeto en el Paso 1 antes de ligar.");

            _memoriaFisica.Clear();
            _bytesModificados.Clear();
            _minDirVisual = 0xFFFFFF;
            _maxDirVisual = 0;

            DirSc = DirProg;
            DirEj = DirProg;

            foreach (var archivo in ArchivosCargados)
            {
                int lonSc = 0;

                foreach (string regRaw in archivo.Registros)
                {
                    if (string.IsNullOrWhiteSpace(regRaw)) continue;
                    string reg = regRaw.TrimEnd();

                    if (reg.StartsWith("H"))
                    {
                        lonSc = Convert.ToInt32(reg.Substring(reg.Length - 6, 6), 16);
                    }
                    else if (reg.StartsWith("T"))
                    {
                        int dirT = Convert.ToInt32(reg.Substring(1, 6), 16);
                        string codigoHex = reg.Substring(9);
                        int dirFisica = DirSc + dirT;

                        if (dirFisica < _minDirVisual) _minDirVisual = dirFisica;
                        if (dirFisica + (codigoHex.Length / 2) > _maxDirVisual)
                            _maxDirVisual = dirFisica + (codigoHex.Length / 2);

                        for (int i = 0; i < codigoHex.Length; i += 2)
                        {
                            byte valor = Convert.ToByte(codigoHex.Substring(i, 2), 16);
                            _memoriaFisica[dirFisica + (i / 2)] = valor;
                        }
                    }
                    else if (reg.StartsWith("M"))
                    {
                        int dirM = Convert.ToInt32(reg.Substring(1, 6), 16);
                        int longitudMediosBytes = Convert.ToInt32(reg.Substring(7, 2), 16);
                        char signo = reg[9];
                        string simbolo = reg.Substring(10).Trim();

                        var elemento = TABSE.FirstOrDefault(t => t.Simbolo == simbolo || t.SeccionControl == simbolo);
                        if (elemento == null)
                            throw new Exception($"Símbolo externo indefinido: {simbolo}");

                        int dirFisicaMod = DirSc + dirM;
                        ModificarMemoria(dirFisicaMod, longitudMediosBytes, signo, elemento.Direccion);
                    }
                    else if (reg.StartsWith("E") && reg.Length >= 7)
                    {
                        int dirE = Convert.ToInt32(reg.Substring(1, 6), 16);
                        DirEj = DirSc + dirE;
                    }
                }

                DirSc += lonSc;
            }

            Paso2Completado = true;
        }

        private void ModificarMemoria(int dirBase, int mediosBytes, char signo, int valorSimbolo)
        {
            byte b1 = _memoriaFisica.TryGetValue(dirBase, out byte v1) ? v1 : (byte)0xFF;
            byte b2 = _memoriaFisica.TryGetValue(dirBase + 1, out byte v2) ? v2 : (byte)0xFF;
            byte b3 = _memoriaFisica.TryGetValue(dirBase + 2, out byte v3) ? v3 : (byte)0xFF;

            int valorOriginal = (b1 << 16) | (b2 << 8) | b3;
            int valorModificado = valorOriginal;

            if (mediosBytes == 5)
            {
                int preservado = valorOriginal & 0xF00000;
                int aModificar = valorOriginal & 0x0FFFFF;

                if (signo == '+') aModificar += valorSimbolo;
                else if (signo == '-') aModificar -= valorSimbolo;

                valorModificado = preservado | (aModificar & 0x0FFFFF);
                _bytesModificados.Add(dirBase + 1);
                _bytesModificados.Add(dirBase + 2);
            }
            else if (mediosBytes == 6)
            {
                int aModificar = valorOriginal & 0xFFFFFF;

                if (signo == '+') aModificar += valorSimbolo;
                else if (signo == '-') aModificar -= valorSimbolo;

                valorModificado = aModificar & 0xFFFFFF;
                _bytesModificados.Add(dirBase);
                _bytesModificados.Add(dirBase + 1);
                _bytesModificados.Add(dirBase + 2);
            }

            _memoriaFisica[dirBase] = (byte)((valorModificado >> 16) & 0xFF);
            _memoriaFisica[dirBase + 1] = (byte)((valorModificado >> 8) & 0xFF);
            _memoriaFisica[dirBase + 2] = (byte)(valorModificado & 0xFF);
        }

        public List<FilaMemoria> ObtenerFilasMemoria()
        {
            var filas = new List<FilaMemoria>();
            if (_memoriaFisica.Count == 0) return filas;

            int inicioVisual = _minDirVisual - (_minDirVisual % 16);
            int finVisual = _maxDirVisual + (16 - (_maxDirVisual % 16));
            bool ultimoFueVacio = false;

            for (int dir = inicioVisual; dir <= finVisual; dir += 16)
            {
                bool filaTieneDatos = false;
                for (int i = 0; i < 16; i++)
                {
                    if (_memoriaFisica.ContainsKey(dir + i))
                    {
                        filaTieneDatos = true;
                        break;
                    }
                }

                if (!filaTieneDatos)
                {
                    if (!ultimoFueVacio)
                    {
                        filas.Add(new FilaMemoria { EsSeparador = true, DireccionHex = "..." });
                        ultimoFueVacio = true;
                    }
                    continue;
                }

                ultimoFueVacio = false;
                var fila = new FilaMemoria { DireccionHex = dir.ToString("X5") };

                for (int i = 0; i < 16; i++)
                {
                    int dirFisica = dir + i;
                    if (_memoriaFisica.TryGetValue(dirFisica, out byte val))
                    {
                        fila.Celdas[i] = new CeldaMemoria
                        {
                            ValorHex = val.ToString("X2"),
                            Existe = true,
                            Modificado = _bytesModificados.Contains(dirFisica)
                        };
                    }
                    else
                    {
                        fila.Celdas[i] = new CeldaMemoria
                        {
                            ValorHex = "FF",
                            Existe = false,
                            Modificado = false
                        };
                    }
                }

                filas.Add(fila);
            }

            return filas;
        }

        public void Limpiar()
        {
            DirProg = 0;
            DirSc = 0;
            DirEj = 0;
            Paso2Completado = false;
            ArchivosCargados.Clear();
            TABSE.Clear();
            _memoriaFisica.Clear();
            _bytesModificados.Clear();
            _minDirVisual = 0xFFFFFF;
            _maxDirVisual = 0;
        }
    }
}
