// Microsoft.Xna.Framework.Matrix: cameras, projections and billboards (XNA 4.0, right-handed).
using System;

namespace Microsoft.Xna.Framework
{
    public partial struct Matrix
    {
        public static Matrix CreateLookAt(Vector3 cameraPosition, Vector3 cameraTarget, Vector3 cameraUpVector)
        { Matrix r; CreateLookAt(ref cameraPosition, ref cameraTarget, ref cameraUpVector, out r); return r; }
        public static void CreateLookAt(ref Vector3 cameraPosition, ref Vector3 cameraTarget, ref Vector3 cameraUpVector, out Matrix result)
        {
            Vector3 vector = Vector3.Normalize(cameraPosition - cameraTarget);
            Vector3 vector2 = Vector3.Normalize(Vector3.Cross(cameraUpVector, vector));
            Vector3 vector3 = Vector3.Cross(vector, vector2);
            result.M11 = vector2.X; result.M12 = vector3.X; result.M13 = vector.X; result.M14 = 0f;
            result.M21 = vector2.Y; result.M22 = vector3.Y; result.M23 = vector.Y; result.M24 = 0f;
            result.M31 = vector2.Z; result.M32 = vector3.Z; result.M33 = vector.Z; result.M34 = 0f;
            result.M41 = 0f - Vector3.Dot(vector2, cameraPosition);
            result.M42 = 0f - Vector3.Dot(vector3, cameraPosition);
            result.M43 = 0f - Vector3.Dot(vector, cameraPosition);
            result.M44 = 1f;
        }

        static void CheckNearFar(float nearPlaneDistance, float farPlaneDistance)
        {
            if (nearPlaneDistance <= 0f) throw new ArgumentOutOfRangeException("nearPlaneDistance");
            if (farPlaneDistance <= 0f) throw new ArgumentOutOfRangeException("farPlaneDistance");
            if (nearPlaneDistance >= farPlaneDistance) throw new ArgumentOutOfRangeException("nearPlaneDistance");
        }

        public static Matrix CreatePerspectiveFieldOfView(float fieldOfView, float aspectRatio, float nearPlaneDistance, float farPlaneDistance)
        { Matrix r; CreatePerspectiveFieldOfView(fieldOfView, aspectRatio, nearPlaneDistance, farPlaneDistance, out r); return r; }
        public static void CreatePerspectiveFieldOfView(float fieldOfView, float aspectRatio, float nearPlaneDistance, float farPlaneDistance, out Matrix result)
        {
            if (fieldOfView <= 0f || fieldOfView >= 3.141593f) throw new ArgumentOutOfRangeException("fieldOfView");
            CheckNearFar(nearPlaneDistance, farPlaneDistance);
            float num = 1f / (float)Math.Tan(fieldOfView * 0.5f);
            float num2 = num / aspectRatio;
            result.M11 = num2; result.M12 = result.M13 = result.M14 = 0f;
            result.M22 = num; result.M21 = result.M23 = result.M24 = 0f;
            result.M31 = result.M32 = 0f;
            result.M33 = farPlaneDistance / (nearPlaneDistance - farPlaneDistance);
            result.M34 = -1f;
            result.M41 = result.M42 = result.M44 = 0f;
            result.M43 = nearPlaneDistance * farPlaneDistance / (nearPlaneDistance - farPlaneDistance);
        }
        public static Matrix CreatePerspective(float width, float height, float nearPlaneDistance, float farPlaneDistance)
        { Matrix r; CreatePerspective(width, height, nearPlaneDistance, farPlaneDistance, out r); return r; }
        public static void CreatePerspective(float width, float height, float nearPlaneDistance, float farPlaneDistance, out Matrix result)
        {
            CheckNearFar(nearPlaneDistance, farPlaneDistance);
            result.M11 = 2f * nearPlaneDistance / width; result.M12 = result.M13 = result.M14 = 0f;
            result.M22 = 2f * nearPlaneDistance / height; result.M21 = result.M23 = result.M24 = 0f;
            result.M33 = farPlaneDistance / (nearPlaneDistance - farPlaneDistance);
            result.M31 = result.M32 = 0f;
            result.M34 = -1f;
            result.M41 = result.M42 = result.M44 = 0f;
            result.M43 = nearPlaneDistance * farPlaneDistance / (nearPlaneDistance - farPlaneDistance);
        }
        public static Matrix CreatePerspectiveOffCenter(float left, float right, float bottom, float top, float nearPlaneDistance, float farPlaneDistance)
        { Matrix r; CreatePerspectiveOffCenter(left, right, bottom, top, nearPlaneDistance, farPlaneDistance, out r); return r; }
        public static void CreatePerspectiveOffCenter(float left, float right, float bottom, float top, float nearPlaneDistance, float farPlaneDistance, out Matrix result)
        {
            CheckNearFar(nearPlaneDistance, farPlaneDistance);
            result.M11 = 2f * nearPlaneDistance / (right - left); result.M12 = result.M13 = result.M14 = 0f;
            result.M22 = 2f * nearPlaneDistance / (top - bottom); result.M21 = result.M23 = result.M24 = 0f;
            result.M31 = (left + right) / (right - left);
            result.M32 = (top + bottom) / (top - bottom);
            result.M33 = farPlaneDistance / (nearPlaneDistance - farPlaneDistance);
            result.M34 = -1f;
            result.M43 = nearPlaneDistance * farPlaneDistance / (nearPlaneDistance - farPlaneDistance);
            result.M41 = result.M42 = result.M44 = 0f;
        }
        public static Matrix CreateOrthographic(float width, float height, float zNearPlane, float zFarPlane)
        { Matrix r; CreateOrthographic(width, height, zNearPlane, zFarPlane, out r); return r; }
        public static void CreateOrthographic(float width, float height, float zNearPlane, float zFarPlane, out Matrix result)
        {
            result.M11 = 2f / width; result.M12 = result.M13 = result.M14 = 0f;
            result.M22 = 2f / height; result.M21 = result.M23 = result.M24 = 0f;
            result.M33 = 1f / (zNearPlane - zFarPlane); result.M31 = result.M32 = result.M34 = 0f;
            result.M41 = result.M42 = 0f;
            result.M43 = zNearPlane / (zNearPlane - zFarPlane);
            result.M44 = 1f;
        }
        public static Matrix CreateOrthographicOffCenter(float left, float right, float bottom, float top, float zNearPlane, float zFarPlane)
        { Matrix r; CreateOrthographicOffCenter(left, right, bottom, top, zNearPlane, zFarPlane, out r); return r; }
        public static void CreateOrthographicOffCenter(float left, float right, float bottom, float top, float zNearPlane, float zFarPlane, out Matrix result)
        {
            result.M11 = 2f / (right - left); result.M12 = result.M13 = result.M14 = 0f;
            result.M22 = 2f / (top - bottom); result.M21 = result.M23 = result.M24 = 0f;
            result.M33 = 1f / (zNearPlane - zFarPlane); result.M31 = result.M32 = result.M34 = 0f;
            result.M41 = (left + right) / (left - right);
            result.M42 = (top + bottom) / (bottom - top);
            result.M43 = zNearPlane / (zNearPlane - zFarPlane);
            result.M44 = 1f;
        }

        public static Matrix CreateBillboard(Vector3 objectPosition, Vector3 cameraPosition, Vector3 cameraUpVector, Vector3? cameraForwardVector)
        { Matrix r; CreateBillboard(ref objectPosition, ref cameraPosition, ref cameraUpVector, cameraForwardVector, out r); return r; }
        public static void CreateBillboard(ref Vector3 objectPosition, ref Vector3 cameraPosition, ref Vector3 cameraUpVector, Vector3? cameraForwardVector, out Matrix result)
        {
            Vector3 vector;
            vector.X = objectPosition.X - cameraPosition.X;
            vector.Y = objectPosition.Y - cameraPosition.Y;
            vector.Z = objectPosition.Z - cameraPosition.Z;
            float num = vector.LengthSquared();
            if (num < 0.0001f) vector = cameraForwardVector.HasValue ? -cameraForwardVector.GetValueOrDefault() : Vector3.Forward;
            else Vector3.Multiply(ref vector, 1f / (float)Math.Sqrt(num), out vector);
            Vector3 vector2, vector3;
            Vector3.Cross(ref cameraUpVector, ref vector, out vector3);
            vector3.Normalize();
            Vector3.Cross(ref vector, ref vector3, out vector2);
            result.M11 = vector3.X; result.M12 = vector3.Y; result.M13 = vector3.Z; result.M14 = 0f;
            result.M21 = vector2.X; result.M22 = vector2.Y; result.M23 = vector2.Z; result.M24 = 0f;
            result.M31 = vector.X; result.M32 = vector.Y; result.M33 = vector.Z; result.M34 = 0f;
            result.M41 = objectPosition.X; result.M42 = objectPosition.Y; result.M43 = objectPosition.Z; result.M44 = 1f;
        }

        public static Matrix CreateConstrainedBillboard(Vector3 objectPosition, Vector3 cameraPosition, Vector3 rotateAxis, Vector3? cameraForwardVector, Vector3? objectForwardVector)
        { Matrix r; CreateConstrainedBillboard(ref objectPosition, ref cameraPosition, ref rotateAxis, cameraForwardVector, objectForwardVector, out r); return r; }
        public static void CreateConstrainedBillboard(ref Vector3 objectPosition, ref Vector3 cameraPosition, ref Vector3 rotateAxis, Vector3? cameraForwardVector, Vector3? objectForwardVector, out Matrix result)
        {
            float num;
            Vector3 vector, vector3, vector4;
            vector4.X = objectPosition.X - cameraPosition.X;
            vector4.Y = objectPosition.Y - cameraPosition.Y;
            vector4.Z = objectPosition.Z - cameraPosition.Z;
            float num2 = vector4.LengthSquared();
            if (num2 < 0.0001f) vector4 = cameraForwardVector.HasValue ? -cameraForwardVector.GetValueOrDefault() : Vector3.Forward;
            else Vector3.Multiply(ref vector4, 1f / (float)Math.Sqrt(num2), out vector4);
            Vector3 vector2 = rotateAxis;
            Vector3.Dot(ref rotateAxis, ref vector4, out num);
            if (Math.Abs(num) > 0.9982547f)
            {
                Vector3 forward = Vector3.Forward;
                if (objectForwardVector.HasValue)
                {
                    vector = objectForwardVector.GetValueOrDefault();
                    Vector3.Dot(ref rotateAxis, ref vector, out num);
                    if (Math.Abs(num) > 0.9982547f)
                    {
                        Vector3.Dot(ref rotateAxis, ref forward, out num);
                        vector = Math.Abs(num) > 0.9982547f ? Vector3.Right : Vector3.Forward;
                    }
                }
                else
                {
                    Vector3.Dot(ref rotateAxis, ref forward, out num);
                    vector = Math.Abs(num) > 0.9982547f ? Vector3.Right : Vector3.Forward;
                }
                Vector3.Cross(ref rotateAxis, ref vector, out vector3);
                vector3.Normalize();
                Vector3.Cross(ref vector3, ref rotateAxis, out vector);
                vector.Normalize();
            }
            else
            {
                Vector3.Cross(ref rotateAxis, ref vector4, out vector3);
                vector3.Normalize();
                Vector3.Cross(ref vector3, ref vector2, out vector);
                vector.Normalize();
            }
            result.M11 = vector3.X; result.M12 = vector3.Y; result.M13 = vector3.Z; result.M14 = 0f;
            result.M21 = vector2.X; result.M22 = vector2.Y; result.M23 = vector2.Z; result.M24 = 0f;
            result.M31 = vector.X; result.M32 = vector.Y; result.M33 = vector.Z; result.M34 = 0f;
            result.M41 = objectPosition.X; result.M42 = objectPosition.Y; result.M43 = objectPosition.Z; result.M44 = 1f;
        }
    }
}
