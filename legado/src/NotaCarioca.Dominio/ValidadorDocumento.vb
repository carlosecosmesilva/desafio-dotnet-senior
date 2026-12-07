Imports System
Imports System.Text

Public Class ValidadorDocumento

    Public Shared Function SomenteDigitos(ByVal doc As String) As String
        If doc Is Nothing Then Return ""
        Dim sb As New StringBuilder()
        For Each c As Char In doc
            If Char.IsDigit(c) Then sb.Append(c)
        Next
        Return sb.ToString()
    End Function

    Public Shared Function NormalizarCpfOuCnpj(ByVal doc As String) As String
        Dim normalizado As String = NormalizarCnpj(doc)
        If ContemLetraAscii(normalizado) Then Return normalizado

        Dim digitos As String = SomenteDigitos(doc)
        If digitos.Length = 11 OrElse digitos.Length = 14 Then Return digitos
        Return normalizado
    End Function

    Private Shared Function NormalizarCnpj(ByVal doc As String) As String
        If doc Is Nothing Then Return ""
        Dim sb As New StringBuilder()
        For Each c As Char In doc.Trim()
            If c = "."c OrElse c = "/"c OrElse c = "-"c Then Continue For
            sb.Append(Char.ToUpperInvariant(c))
        Next
        Return sb.ToString()
    End Function

    Public Shared Function ParaNumero(ByVal doc As String) As Long
        Dim d As String = SomenteDigitos(doc)
        If d = "" Then Return 0
        Return CLng(d)
    End Function

    Public Shared Function ValidarCpf(ByVal doc As String) As Boolean
        Dim d As String = SomenteDigitos(doc)
        If d.Length <> 11 Then Return False
        If Not IsNumeric(d) Then Return False
        If TodosIguais(d) Then Return False

        Dim soma As Integer = 0
        For i As Integer = 0 To 8
            soma += CInt(d.Substring(i, 1)) * (10 - i)
        Next
        Dim dv1 As Integer = (soma * 10) Mod 11
        If dv1 = 10 Then dv1 = 0
        If dv1 <> CInt(d.Substring(9, 1)) Then Return False

        soma = 0
        For i As Integer = 0 To 9
            soma += CInt(d.Substring(i, 1)) * (11 - i)
        Next
        Dim dv2 As Integer = (soma * 10) Mod 11
        If dv2 = 10 Then dv2 = 0
        Return dv2 = CInt(d.Substring(10, 1))
    End Function

    Public Shared Function ValidarCnpj(ByVal doc As String) As Boolean
        Dim d As String = NormalizarCnpj(doc)
        If d.Length <> 14 Then Return False
        If TodosIguais(d) Then Return False

        For i As Integer = 0 To 11
            If Not EhAlfanumericoAscii(d(i)) Then Return False
        Next
        For i As Integer = 12 To 13
            If d(i) < "0"c OrElse d(i) > "9"c Then Return False
        Next

        Dim pesos1() As Integer = {5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2}
        Dim pesos2() As Integer = {6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2}

        Dim dv1 As Integer = CalcularDigitoCnpj(d, pesos1, 12)
        If dv1 <> CInt(d.Substring(12, 1)) Then Return False

        Dim dv2 As Integer = CalcularDigitoCnpj(d, pesos2, 13)
        Return dv2 = CInt(d.Substring(13, 1))
    End Function

    Public Shared Function ValidarCpfOuCnpj(ByVal doc As String) As Boolean
        Dim cnpj As String = NormalizarCnpj(doc)
        If ContemLetraAscii(cnpj) Then Return ValidarCnpj(cnpj)

        Dim d As String = SomenteDigitos(doc)
        If d.Length = 11 Then Return ValidarCpf(d)
        If d.Length = 14 Then Return ValidarCnpj(d)
        Return False
    End Function

    Private Shared Function CalcularDigitoCnpj(ByVal d As String, ByVal pesos() As Integer, ByVal quantidade As Integer) As Integer
        Dim soma As Integer = 0
        For i As Integer = 0 To quantidade - 1
            soma += (AscW(d(i)) - AscW("0"c)) * pesos(i)
        Next
        Dim resto As Integer = soma Mod 11
        Return If(resto < 2, 0, 11 - resto)
    End Function

    Private Shared Function EhAlfanumericoAscii(ByVal c As Char) As Boolean
        Return (c >= "0"c AndAlso c <= "9"c) OrElse
               (c >= "A"c AndAlso c <= "Z"c)
    End Function

    Private Shared Function ContemLetraAscii(ByVal d As String) As Boolean
        For Each c As Char In d
            If c >= "A"c AndAlso c <= "Z"c Then Return True
        Next
        Return False
    End Function

    Private Shared Function TodosIguais(ByVal d As String) As Boolean
        For i As Integer = 1 To d.Length - 1
            If d(i) <> d(0) Then Return False
        Next
        Return True
    End Function

End Class
