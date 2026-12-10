// Funções da 4.9 que precisam de mais do que gravar um valor: detecção e limpezas.
using System;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace REIOtimizador
{
    public static class Extras
    {
        static object Ler(RegistryKey raiz, string path, string nome)
        {
            try { using (var k = raiz.OpenSubKey(path)) return k == null ? null : k.GetValue(nome); } catch { return null; }
        }

        // memória virtual desligada: PagingFiles existe e está vazio (sem nenhum arquivo de paginação)
        public static bool PaginacaoDesligada()
        {
            var v = Ler(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management", "PagingFiles") as string[];
            return v != null && v.All(string.IsNullOrWhiteSpace);
        }
    }
}
